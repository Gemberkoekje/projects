namespace GemberMarket.Core.Content;

/// <summary>What moves an owner's goodwill (BUILD_BRIEF §6.9); losses are scaled by the owner's personality.</summary>
public sealed record GoodwillBalance
{
    /// <summary>Lost for a missed slot.</summary>
    public required double SlotMissed { get; init; }

    /// <summary>Lost per minute the van was late on top.</summary>
    public required double PerMinuteLate { get; init; }

    /// <summary>The most one missed slot costs, before the personality.</summary>
    public required double MaxPerMiss { get; init; }

    /// <summary>Lost per case short of an order, unless its cause was unforeseeable.</summary>
    public required double ShortPerCase { get; init; }

    /// <summary>Lost per hour a shelf is empty while the store is open.</summary>
    public required double EmptyShelfPerHour { get; init; }

    /// <summary>Lost per case of waste the owner blames on the chain.</summary>
    public required double WastePerCase { get; init; }

    /// <summary>Lost per case the store had to throw out to make room.</summary>
    public required double MadeRoomPerCase { get; init; }

    /// <summary>Gained for a delivery inside its slot.</summary>
    public required double OnTime { get; init; }
}
