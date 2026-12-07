using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>A session the phone can play (PLAN.md D38): warm-up, sets in rounds with rest, cool-down.</summary>
public sealed record PlannedSession
{
    /// <summary>No session: a rest day's proposal, or the option an unwell stop takes away.</summary>
    public static readonly PlannedSession None = new PlannedSession();

    /// <summary>Which session this is: the proposal or the lighter one.</summary>
    public SessionVariant Variant { get; init; }

    /// <summary>The computed length in whole minutes: the number shown, and the one logged as planned.</summary>
    public int Minutes { get; init; }

    /// <summary>The computed length in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>The rounds, the last one possibly partial.</summary>
    public int Rounds { get; init; }

    /// <summary>The warm-up exercise; its target is the warm-up's seconds.</summary>
    public PlanExercise WarmUp { get; init; } = PlanExercise.None;

    /// <summary>The cool-down exercise; its target is the cool-down's seconds.</summary>
    public PlanExercise CoolDown { get; init; } = PlanExercise.None;

    /// <summary>The exercises, in the order of a round.</summary>
    public IReadOnlyList<PlanItem> Items { get; init; } = [];

    /// <summary>Every step of the player, in order.</summary>
    public IReadOnlyList<PlanStep> Steps { get; init; } = [];
}
