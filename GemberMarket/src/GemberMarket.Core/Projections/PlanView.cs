using GemberMarket.Core.Commands;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Projections;

/// <summary>
/// Today as the planning screen shows it (BUILD_BRIEF §8.1): the trips with their estimated or actual times, what the
/// plan would be refused for, the stores' orders, the fleet and the depot. A snapshot; take a new one after a command
/// or while the clock runs.
/// </summary>
public sealed record PlanView
{
    /// <summary>The day, 0-based.</summary>
    public required int Day { get; init; }

    /// <summary>The weekday of <see cref="Day"/>.</summary>
    public required Weekday Weekday { get; init; }

    /// <summary>The phase of the day.</summary>
    public required DayPhase Phase { get; init; }

    /// <summary>Game seconds now.</summary>
    public required int Now { get; init; }

    /// <summary>Game seconds the plan phase starts at today.</summary>
    public required int PlanTime { get; init; }

    /// <summary>Game seconds today's day ends at.</summary>
    public required int DayEnd { get; init; }

    /// <summary>Today's trips, in the order they were created; deleted ones are left out.</summary>
    public required IReadOnlyList<TripView> Trips { get; init; }

    /// <summary>
    /// In the plan phase, every reason StartDay would refuse the plan as it stands; empty when it would run, and in
    /// the other phases.
    /// </summary>
    public required IReadOnlyList<Rejection> Problems { get; init; }

    /// <summary>The scenario's stores, in its order.</summary>
    public required IReadOnlyList<StoreView> Stores { get; init; }

    /// <summary>The scenario's vehicles, in its order.</summary>
    public required IReadOnlyList<VehicleView> Vehicles { get; init; }

    /// <summary>The scenario's drivers, in its order.</summary>
    public required IReadOnlyList<DriverView> Drivers { get; init; }

    /// <summary>The map node the depot is at.</summary>
    public required int DepotNode { get; init; }

    /// <summary>The depot's name.</summary>
    public required string DepotName { get; init; }

    /// <summary>The scenario's lines at the depot, in its order.</summary>
    public required IReadOnlyList<DepotLineView> Depot { get; init; }
}
