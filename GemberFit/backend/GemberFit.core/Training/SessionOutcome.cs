namespace GemberFit.core.Training;

/// <summary>How a session ended (PLAN.md D43).</summary>
public enum SessionOutcome
{
    /// <summary>Not set: never in a log.</summary>
    None = 0,

    /// <summary>Played to the end, cool-down included (D34).</summary>
    Completed = 1,

    /// <summary>"Training beëindigen" in the pause sheet.</summary>
    Ended = 2,

    /// <summary>The red stop button, with a reason.</summary>
    Stopped = 3,
}
