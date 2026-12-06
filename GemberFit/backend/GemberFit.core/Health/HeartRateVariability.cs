namespace GemberFit.core.Health;

/// <summary>
/// A heart-rate variability measurement (<c>HeartRateVariabilityRmssdRecord</c>). Mi Fitness
/// probably never writes one; the model has to work without it.
/// </summary>
public sealed record HeartRateVariability : HealthRecord
{
    /// <summary>RMSSD in milliseconds.</summary>
    public double RmssdMillis { get; init; }

    /// <inheritdoc />
    public override RecordType Type => RecordType.HeartRateVariability;
}
