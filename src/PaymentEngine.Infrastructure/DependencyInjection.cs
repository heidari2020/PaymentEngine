using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PaymentEngine.Application.Abstractions;
using PaymentEngine.Infrastructure.Messaging.Consumers;
using PaymentEngine.Infrastructure.Persistence;
using PaymentEngine.Infrastructure.Persistence.Outbox;
using PaymentEngine.Infrastructure.Persistence.Repositories;
using StackExchange.Redis;

namespace PaymentEngine.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var redisConnection = configuration.GetConnectionString("Redis") ?? "localhost:6379";
        var sqlConnection = configuration.GetConnectionString("SqlServer")!;

        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));
        services.AddScoped<IIdempotencyService, RedisIdempotencyService>();

        services.AddDbContext<PaymentDbContext>(options => options.UseSqlServer(sqlConnection));
        services.AddScoped<IPaymentAccountRepository, PaymentAccountRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        services.AddMassTransit(cfg =>
        {
            cfg.SetKebabCaseEndpointNameFormatter();

            cfg.AddConsumer<AccountDebitedConsumer>();
            cfg.AddConsumer<AccountCreditedConsumer>();

            cfg.UsingRabbitMq((context, rabbitCfg) =>
            {
                var host = configuration["RabbitMq:Host"] ?? "localhost";
                var username = configuration["RabbitMq:Username"] ?? "guest";
                var password = configuration["RabbitMq:Password"] ?? "guest";

                rabbitCfg.Host(host, "/", h =>
                {
                    h.Username(username);
                    h.Password(password);
                });

                rabbitCfg.UseMessageRetry(r =>
                    r.Exponential(
                        retryLimit: 3,
                        minInterval: TimeSpan.FromSeconds(1),
                        maxInterval: TimeSpan.FromSeconds(10),
                        intervalDelta: TimeSpan.FromSeconds(2)));

                rabbitCfg.ConfigureEndpoints(context);
            });
        });

        services.AddHostedService<OutboxBackgroundProcessor>();

        return services;
    }
}