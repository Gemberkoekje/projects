using GemberMarket.Core.Game;

namespace GemberMarket.Core.Projections;

/// <summary>
/// One of today's trips. Before StartDay its times are the planner's estimate of the plan as it stands; after, they are
/// the plan as committed, and the actual times fill in as the day runs.
/// </summary>
public sealed record TripView
{
    /// <summary>The trip's id.</summary>
    public required string Id { get; init; }

    /// <summary>The vehicle's id.</summary>
    public required string Vehicle { get; init; }

    /// <summary>The vehicle's name.</summary>
    public required string VehicleName { get; init; }

    /// <summary>The driver's id.</summary>
    public required string Driver { get; init; }

    /// <summary>The driver's name.</summary>
    public required string DriverName { get; init; }

    /// <summary>Game seconds the trip is planned to leave the depot.</summary>
    public required int Depart { get; init; }

    /// <summary>
    /// False when the planner has no estimate yet (no stops, or no legal route); <see cref="LoadStart"/> and
    /// <see cref="Return"/> then only bracket the loading.
    /// </summary>
    public required bool Estimated { get; init; }

    /// <summary>Game seconds the loading is planned to start.</summary>
    public required int LoadStart { get; init; }

    /// <summary>Game seconds the trip is planned back at the depot.</summary>
    public required int Return { get; init; }

    /// <summary>The planned length in kilometres.</summary>
    public required double Km { get; init; }

    /// <summary>The roll cages the planned loads fill; each stop rounds up on its own.</summary>
    public required int Cages { get; init; }

    /// <summary>The roll cages the vehicle carries.</summary>
    public required int CageCapacity { get; init; }

    /// <summary>Where the trip stands.</summary>
    public required TripStatus Status { get; init; }

    /// <summary>Game seconds the loading started, or −1.</summary>
    public required int LoadStarted { get; init; }

    /// <summary>Game seconds it left the depot, or −1.</summary>
    public required int Departed { get; init; }

    /// <summary>Game seconds it was back, or −1.</summary>
    public required int Returned { get; init; }

    /// <summary>The stops in order.</summary>
    public required IReadOnlyList<StopView> Stops { get; init; }
}
