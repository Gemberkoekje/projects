using GemberMarket.Core.Game;

namespace GemberMarket.Core.Projections;

/// <summary>A store of the scenario: where it is, its hours, and per line its orders and stock.</summary>
public sealed record StoreView
{
    /// <summary>The store's id.</summary>
    public required string Id { get; init; }

    /// <summary>The store's name.</summary>
    public required string Name { get; init; }

    /// <summary>The map node the store is at.</summary>
    public required int Node { get; init; }

    /// <summary>The delivery slots.</summary>
    public required IReadOnlyList<TimeWindow> Slots { get; init; }

    /// <summary>The hours staff are there to receive a delivery.</summary>
    public required TimeWindow Receiving { get; init; }

    /// <summary>The opening hours.</summary>
    public required TimeWindow Open { get; init; }

    /// <summary>The scenario's lines, in its order.</summary>
    public required IReadOnlyList<StoreLineView> Lines { get; init; }
}
