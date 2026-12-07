namespace GemberFit.core.Planning;

/// <summary>One line under the headline on Vandaag (PLAN.md D40).</summary>
public sealed record PlanReason
{
    /// <summary>The dot's colour.</summary>
    public ReasonTone Tone { get; init; }

    /// <summary>The Dutch text, a fixed one until slice 6.</summary>
    public string Text { get; init; } = string.Empty;
}
