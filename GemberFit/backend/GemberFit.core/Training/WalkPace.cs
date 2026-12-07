namespace GemberFit.core.Training;

/// <summary>The pace of a stretch of the walk (PLAN.md D53).</summary>
public enum WalkPace
{
    /// <summary>Not set: never in a plan or a log.</summary>
    None = 0,

    /// <summary>"Rustig": an easy walk.</summary>
    Easy = 1,

    /// <summary>"Stevig": a brisk walk.</summary>
    Brisk = 2,
}
