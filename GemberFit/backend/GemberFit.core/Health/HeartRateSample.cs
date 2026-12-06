namespace GemberFit.core.Health;

/// <summary>One heart-rate measurement within a <see cref="HeartRate"/> record.</summary>
public sealed record HeartRateSample
{
    /// <summary>When it was measured.</summary>
    public DateTimeOffset Time { get; init; }

    /// <summary>Beats per minute.</summary>
    public int Bpm { get; init; }
}
