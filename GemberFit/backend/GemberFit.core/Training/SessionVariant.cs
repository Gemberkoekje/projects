namespace GemberFit.core.Training;

/// <summary>Which of the day's sessions was played (PLAN.md D43).</summary>
public enum SessionVariant
{
    /// <summary>Not set: never in a log.</summary>
    None = 0,

    /// <summary>The plan's own session. Only these move the targets and the baseline (D34, D45).</summary>
    Proposal = 1,

    /// <summary>"Lichter maken": 10 minutes of easier versions (D38).</summary>
    Lighter = 2,

    /// <summary>A rest day's "Toch 10 minuten rustig bewegen", which plays the lighter session (D38).</summary>
    RestOption = 3,
}
