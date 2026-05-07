using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace task4_frameworks.Services;

public sealed class ReadinessHealthCheck : IHealthCheck
{
    private readonly DegradationService _degradation;

    public ReadinessHealthCheck(DegradationService degradation)
    {
        _degradation = degradation;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_degradation.IsCritical
            ? HealthCheckResult.Unhealthy("Critical degradation is active")
            : HealthCheckResult.Healthy("Application is ready"));
    }
}
