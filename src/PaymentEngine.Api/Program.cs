using PaymentEngine.Api.Middleware;
using PaymentEngine.Application.Abstractions;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var redisConnectionString = builder.Configuration.GetConnectionString("Redis")
                            ?? "localhost:6379";

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(redisConnectionString);
    options.AbortOnConnectFail = false;
    return ConnectionMultiplexer.Connect(options);
});

builder.Services.AddScoped<IIdempotencyService, RedisIdempotencyService>();

var app = builder.Build();


app.UseMiddleware<IdempotencyMiddleware>();
app.MapPost("/api/payments", async () =>
{
    await Task.Delay(3000);

    return Results.Ok(new
    {
        Status = "Processed",
        ProcessedAt = DateTime.UtcNow
    });
});

app.Run();