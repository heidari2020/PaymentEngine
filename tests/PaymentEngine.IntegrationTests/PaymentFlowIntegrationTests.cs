using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using PaymentEngine.Infrastructure.Persistence;

namespace PaymentEngine.IntegrationTests;

public class PaymentFlowIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string SqlConnectionString =
        "Server=127.0.0.1,14333;Database=PaymentEngineDb;User Id=sa;Password=StrongPassword123!;Encrypt=False;TrustServerCertificate=True;Connect Timeout=15;";

    private readonly HttpClient _client;

    public PaymentFlowIntegrationTests(WebApplicationFactory<Program> factory)
    {
        var configuredFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:SqlServer"] = SqlConnectionString,
                    ["ConnectionStrings:Redis"] = "127.0.0.1:6379",
                    ["RabbitMq:Host"] = "127.0.0.1",
                    ["RabbitMq:Username"] = "guest",
                    ["RabbitMq:Password"] = "guest",
                    ["OpenTelemetry:OtlpEndpoint"] = "http://127.0.0.1:4317"
                });
            });

            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<PaymentDbContext>));
                if (descriptor is not null)
                {
                    services.Remove(descriptor);
                }

                services.AddDbContext<PaymentDbContext>(options =>
                    options.UseSqlServer(SqlConnectionString));
            });
        });

        _client = configuredFactory.CreateClient();
    }



    [Fact]
    public async Task HealthReady_WhenAllContainersAreRunning_ShouldReturnHealthy()
    {
        // Act
        var response = await _client.GetAsync("/health/ready");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Healthy");
    }

    [Fact]
    public async Task ExecutePayment_WithSameIdempotencyKey_ShouldDebitOnlyOnce()
    {
        // Arrange
        var accountsBefore = await _client.GetFromJsonAsync<List<AccountDto>>("/api/accounts");
        var sourceBefore = accountsBefore!.First(a => a.Iban == "DE1234567890");
        var targetBefore = accountsBefore!.First(a => a.Iban == "DE0987654321");

        const decimal transferAmount = 10m;
        var idempotencyKey = Guid.NewGuid().ToString();
        var payload = new
        {
            fromAccount = sourceBefore.Iban,
            toAccount = targetBefore.Iban,
            amount = transferAmount,
            reason = "Integration test transfer"
        };

        // Act: First request
        using var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
        {
            Content = JsonContent.Create(payload)
        };
        req1.Headers.Add("Idempotency-Key", idempotencyKey);
        var res1 = await _client.SendAsync(req1);

        // Act: Duplicate retry request with identical Idempotency-Key
        using var req2 = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
        {
            Content = JsonContent.Create(payload)
        };
        req2.Headers.Add("Idempotency-Key", idempotencyKey);
        var res2 = await _client.SendAsync(req2);

        // Assert HTTP responses & Correlation ID header
        res1.StatusCode.Should().Be(HttpStatusCode.OK);
        res2.StatusCode.Should().Be(HttpStatusCode.OK);
        res1.Headers.Contains("X-Correlation-ID").Should().BeTrue();

        // Assert SQL Server balances changed only once
        var accountsAfter = await _client.GetFromJsonAsync<List<AccountDto>>("/api/accounts");
        var sourceAfter = accountsAfter!.First(a => a.Iban == "DE1234567890");
        var targetAfter = accountsAfter!.First(a => a.Iban == "DE0987654321");

        sourceAfter.Balance.Should().Be(sourceBefore.Balance - transferAmount);
        targetAfter.Balance.Should().Be(targetBefore.Balance + transferAmount);
    }

    [Fact]
    public async Task ExecutePayment_WhenBalanceIsInsufficient_ShouldReturnUnprocessableEntity()
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
        {
            Content = JsonContent.Create(new
            {
                fromAccount = "DE1234567890",
                toAccount = "DE0987654321",
                amount = 999_999m,
                reason = "Overdraft integration test"
            })
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    private sealed record AccountDto(Guid Id, string Iban, decimal Balance, string Currency);
}
