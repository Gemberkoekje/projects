namespace GemberFit.core.Health;

/// <summary>A sleep session with its stages, if any (<c>SleepSessionRecord</c>).</summary>
public sealed record SleepSession : HealthRecord
{
    /// <summary>The stages, possibly none.</summary>
    public IReadOnlyList<SleepStage> Stages { get; init; } = [];

    /// <inheritdoc />
    public override RecordType Type => RecordType.Sleep;
}
