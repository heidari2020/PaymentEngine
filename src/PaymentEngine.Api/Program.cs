using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PaymentEngine.Api.Middleware;
using PaymentEngine.Application.Abstractions;
using PaymentEngine.Application.Payments.Commands.ExecutePayment;
using PaymentEngine.Application.Payments.Queries.GetAccounts;
using PaymentEngine.Core.Domain.Entities;
using PaymentEngine.Core.Domain.Exceptions;
using PaymentEngine.Infrastructure.Messaging.Consumers;
using PaymentEngine.Infrastructure.Persistence;
using PaymentEngine.Infrastructure.Persistence.Outbox;
using PaymentEngine.Infrastructure.Persistence.Repositories;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));
builder.Services.AddScoped<IIdempotencyService, RedisIdempotencyService>();

var sqlConnection = builder.Configuration.GetConnectionString("SqlServer")!;
builder.Services.AddDbContext<PaymentDbContext>(options => options.UseSqlServer(sqlConnection));
builder.Services.AddScoped<IPaymentAccountRepository, PaymentAccountRepository>();
builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();

builder.Services.AddMediatR(cfg =>
  cfg.RegisterServicesFromAssembly(typeof(ExecutePaymentCommand).Assembly));

builder.Services.AddMassTransit(cfg =>
{
    cfg.SetKebabCaseEndpointNameFormatter();

    cfg.AddConsumer<AccountDebitedConsumer>();
    cfg.AddConsumer<AccountCreditedConsumer>();

    cfg.UsingRabbitMq((context, rabbitCfg) =>
    {
        var host = builder.Configuration["RabbitMq:Host"] ?? "localhost";
        var username = builder.Configuration["RabbitMq:Username"] ?? "guest";
        var password = builder.Configuration["RabbitMq:Password"] ?? "guest";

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

builder.Services.AddHostedService<OutboxBackgroundProcessor>();

//DataSeed
var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
    await db.Database.MigrateAsync();

    if (!await db.PaymentAccounts.AnyAsync())
    {
        db.PaymentAccounts.AddRange(
            new PaymentAccount(Guid.NewGuid(), "DE1234567890", 1000m, "EUR"),
            new PaymentAccount(Guid.NewGuid(), "DE0987654321", 500m, "EUR")
        );
        await db.SaveChangesAsync();
    }
}

app.UseMiddleware<IdempotencyMiddleware>();
app.MapPost("/api/payments", async (ExecutePaymentCommand command, ISender sender, CancellationToken ct) =>
{
    try
    {
        var result = await sender.Send(command, ct);
        return Results.Ok(result);
    }
    catch (InsufficientFundsException ex)
    {
        return Results.UnprocessableEntity(new { error = ex.Message });
    }
    catch (DomainException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (DbUpdateConcurrencyException)
    {
        return Results.Conflict(new { error = "Account was modified concurrently. Please retry." });
    }
});

app.MapGet("/api/accounts", async (ISender sender, CancellationToken ct) =>
{
    var accounts = await sender.Send(new GetAccountsQuery(), ct);
    return Results.Ok(accounts);
});
app.Run();