namespace GemberFit.core.Health;

/// <summary>A series of heart-rate samples (Health Connect's <c>HeartRateRecord</c>).</summary>
public sealed record HeartRate : HealthRecord
{
    /// <summary>The samples, in the order Health Connect gave them.</summary>
    public IReadOnlyList<HeartRateSample> Samples { get; init; } = [];

    /// <inheritdoc />
    public override RecordType Type => RecordType.HeartRate;
}
