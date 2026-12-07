namespace GemberFit.core.Planning;

/// <summary>What a step of the player is (PLAN.md D38).</summary>
public enum PlanStepKind
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>The warm-up clock.</summary>
    WarmUp = 1,

    /// <summary>A set of an exercise.</summary>
    Set = 2,

    /// <summary>Rest between sets.</summary>
    Rest = 3,

    /// <summary>The cool-down clock.</summary>
    CoolDown = 4,
}
