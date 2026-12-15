using GemberMarket.Core.Game;

namespace GemberMarket.Core.Projections;

/// <summary>A store on a trip: what the plan drops there, when the plan gets there, and what happened.</summary>
public sealed record StopView
{
    /// <summary>The store's id.</summary>
    public required string Store { get; init; }

    /// <summary>The store's name.</summary>
    public required string StoreName { get; init; }

    /// <summary>The planned cases per line; lines with none are left out.</summary>
    public required IReadOnlyList<LoadView> Loads { get; init; }

    /// <summary>The roll cages this stop's loads fill.</summary>
    public required int Cages { get; init; }

    /// <summary>Game seconds the plan reaches the store (estimated before StartDay).</summary>
    public required int Arrival { get; init; }

    /// <summary>Game seconds the plan is done there, after waiting for the slot and unloading.</summary>
    public required int Done { get; init; }

    /// <summary>True when the plan reaches the store after its last slot of the day.</summary>
    public required bool AfterSlot { get; init; }

    /// <summary>Whether <see cref="Slot"/> holds the slot the plan unloads in.</summary>
    public required bool HasSlot { get; init; }

    /// <summary>The delivery slot the plan unloads in: the first that hasn't ended at <see cref="Arrival"/>.</summary>
    public required TimeWindow Slot { get; init; }

    /// <summary>What became of the stop.</summary>
    public required StopState State { get; init; }

    /// <summary>Game seconds the van actually arrived, or −1.</summary>
    public required int Arrived { get; init; }

    /// <summary>Game seconds the unloading started, or −1.</summary>
    public required int UnloadStart { get; init; }

    /// <summary>Game seconds the unloading ends or ended, or −1.</summary>
    public required int UnloadEnd { get; init; }
}
