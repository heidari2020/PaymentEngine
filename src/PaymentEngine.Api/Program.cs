using PaymentEngine.Api.Endpoints;
using PaymentEngine.Api.Extensions;
using PaymentEngine.Api.Middleware;
using PaymentEngine.Application;
using PaymentEngine.Infrastructure;
using PaymentEngine.Infrastructure.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, loggerConfig) =>
    loggerConfig
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddObservability(builder.Configuration)
    .AddApiHealthChecks(builder.Configuration);

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseMiddleware<IdempotencyMiddleware>();

app.MapApiHealthChecks();
app.MapPaymentEndpoints();

app.Run();

public partial class Program { }
