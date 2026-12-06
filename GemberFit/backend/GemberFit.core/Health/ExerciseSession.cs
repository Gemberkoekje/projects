namespace GemberFit.core.Health;

/// <summary>A workout logged on the band (<c>ExerciseSessionRecord</c>): context for that day's load.</summary>
public sealed record ExerciseSession : HealthRecord
{
    /// <summary>Health Connect's exercise type code, kept as is.</summary>
    public int ExerciseType { get; init; }

    /// <summary>The title, if the writing app gave one.</summary>
    public string Title { get; init; } = string.Empty;

    /// <inheritdoc />
    public override RecordType Type => RecordType.Exercise;
}
