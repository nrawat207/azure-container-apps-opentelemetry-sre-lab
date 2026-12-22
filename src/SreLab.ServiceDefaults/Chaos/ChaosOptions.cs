using System.ComponentModel.DataAnnotations;

namespace SreLab.ServiceDefaults.Chaos;

/// <summary>
/// Fault injection settings. Every value is ignored unless <see cref="Enabled"/> is true.
/// Chaos may only be enabled in the environments listed in <see cref="ChaosOptionsValidator"/>.
/// </summary>
public sealed class ChaosOptions
{
    public const string SectionName = "Chaos";

    public bool Enabled { get; set; }

    [Range(0, 60_000)]
    public int LatencyMs { get; set; }

    [Range(0.0, 1.0)]
    public double FailureRate { get; set; }

    [Range(0.0, 1.0)]
    public double PoisonRate { get; set; }

    [Range(0, 60_000)]
    public int ProcessingDelayMs { get; set; }

    public bool FailReadiness { get; set; }
}
