namespace GemberFit.core.Health;

/// <summary>One stage of a <see cref="SleepSession"/>.</summary>
public sealed record SleepStage
{
    /// <summary>When the stage starts.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>When the stage ends.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>Health Connect's stage code, kept as is (for example 4 = light, 5 = deep, 6 = REM).</summary>
    public int Stage { get; init; }
}
