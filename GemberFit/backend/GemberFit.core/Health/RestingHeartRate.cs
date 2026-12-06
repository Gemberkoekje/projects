namespace GemberFit.core.Health;

/// <summary>A resting heart rate, one per day from Mi Fitness (<c>RestingHeartRateRecord</c>).</summary>
public sealed record RestingHeartRate : HealthRecord
{
    /// <summary>Beats per minute.</summary>
    public int Bpm { get; init; }

    /// <inheritdoc />
    public override RecordType Type => RecordType.RestingHeartRate;
}
