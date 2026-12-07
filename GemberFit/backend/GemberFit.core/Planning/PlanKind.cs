namespace GemberFit.core.Planning;

/// <summary>What today's plan suggests (PLAN.md D40); outdoor comes in slice 4 (D33).</summary>
public enum PlanKind
{
    /// <summary>No plan.</summary>
    None = 0,

    /// <summary>An indoor session.</summary>
    Indoor = 1,

    /// <summary>A rest day, usually with the 10-minute option.</summary>
    Rest = 2,
}
