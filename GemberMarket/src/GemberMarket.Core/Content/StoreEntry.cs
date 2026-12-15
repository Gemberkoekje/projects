using GemberMarket.Core.Game;
using GemberMarket.Core.Stores;

namespace GemberMarket.Core.Content;

/// <summary>A store in <c>stores.json</c> (BUILD_BRIEF §6.9). Its id is the map site where vans stop.</summary>
public sealed record StoreEntry
{
    /// <summary>The store's id, the same as its map site's.</summary>
    public required string Id { get; init; }

    /// <summary>The owner's id in <c>owners.json</c>.</summary>
    public required string Owner { get; init; }

    /// <summary>Where the store is.</summary>
    public required StoreLocation Location { get; init; }

    /// <summary>The delivery slots: a van must arrive inside one.</summary>
    public required IReadOnlyList<TimeWindow> Slots { get; init; }

    /// <summary>When someone is there to receive goods.</summary>
    public required TimeWindow Receiving { get; init; }

    /// <summary>Opening hours: the store sells only then.</summary>
    public required TimeWindow Open { get; init; }

    /// <summary>Room per temperature class.</summary>
    public required StoreRoom Room { get; init; }

    /// <summary>Usual sales per line.</summary>
    public required IReadOnlyList<LineDemand> Demand { get; init; }
}
