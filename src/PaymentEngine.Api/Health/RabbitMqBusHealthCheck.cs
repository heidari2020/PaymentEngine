using MassTransit;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace PaymentEngine.Api.Health;

public sealed class RabbitMqBusHealthCheck : IHealthCheck
{
    private readonly IBusControl _busControl;

    public RabbitMqBusHealthCheck(IBusControl busControl)
    {
        _busControl = busControl;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var health = _busControl.CheckHealth();

        return health.Status == BusHealthStatus.Healthy
            ? Task.FromResult(HealthCheckResult.Healthy(health.Description))
            : Task.FromResult(HealthCheckResult.Unhealthy(health.Description, health.Exception));
    }
}