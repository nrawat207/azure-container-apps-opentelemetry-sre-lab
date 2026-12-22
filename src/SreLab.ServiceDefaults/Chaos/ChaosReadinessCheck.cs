using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SreLab.ServiceDefaults.Chaos;

/// <summary>
/// Reports unhealthy readiness when the badrevision scenario is active, so a new revision never becomes ready.
/// </summary>
public sealed class ChaosReadinessCheck(ChaosInjector injector) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(injector.FailReadiness
            ? HealthCheckResult.Unhealthy("Chaos: readiness failure injected.")
            : HealthCheckResult.Healthy());
}
