using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>A walk the phone can play (PLAN.md D53): easy and brisk stretches, no route.</summary>
public sealed record PlannedWalk
{
    /// <summary>No walk: a rest day, or the week cap for walks is used up.</summary>
    public static readonly PlannedWalk None = new PlannedWalk();

    /// <summary>The walk or the lighter one.</summary>
    public SessionVariant Variant { get; init; }

    /// <summary>The length in whole minutes: the number shown, and the one logged as planned.</summary>
    public int Minutes { get; init; }

    /// <summary>The length in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>The stretches, in order.</summary>
    public IReadOnlyList<WalkStretch> Stretches { get; init; } = [];
}
