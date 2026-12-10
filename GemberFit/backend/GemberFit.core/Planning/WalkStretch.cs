using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>One stretch of a planned walk (PLAN.md D53).</summary>
public sealed record WalkStretch
{
    /// <summary>Easy or brisk.</summary>
    public WalkPace Pace { get; init; }

    /// <summary>Its length.</summary>
    public int Seconds { get; init; }
}
