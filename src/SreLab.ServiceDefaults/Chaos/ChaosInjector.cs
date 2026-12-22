using Microsoft.Extensions.Options;

namespace SreLab.ServiceDefaults.Chaos;

/// <summary>
/// Applies the configured faults. Every method is a no-op when chaos is disabled.
/// </summary>
public sealed class ChaosInjector(IOptions<ChaosOptions> options, Random random)
{
    private readonly ChaosOptions _options = options.Value;

    public bool Enabled => _options.Enabled;

    public bool FailReadiness => _options.Enabled && _options.FailReadiness;

    public Task ApplyLatencyAsync(CancellationToken cancellationToken) =>
        Delay(_options.LatencyMs, cancellationToken);

    public Task ApplyProcessingDelayAsync(CancellationToken cancellationToken) =>
        Delay(_options.ProcessingDelayMs, cancellationToken);

    public bool ShouldFail() => _options.Enabled && Roll(_options.FailureRate);

    public bool ShouldPoison() => _options.Enabled && Roll(_options.PoisonRate);

    private bool Roll(double rate) => rate > 0 && random.NextDouble() < rate;

    private Task Delay(int milliseconds, CancellationToken cancellationToken) =>
        _options.Enabled && milliseconds > 0
            ? Task.Delay(milliseconds, cancellationToken)
            : Task.CompletedTask;
}
