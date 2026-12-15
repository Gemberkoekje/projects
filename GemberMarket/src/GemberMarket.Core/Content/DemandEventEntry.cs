using GemberMarket.Core.Goods;

namespace GemberMarket.Core.Content;

/// <summary>
/// Something that raises demand for some days (BUILD_BRIEF §6.5): a heatwave, a holiday, payday or a promotion.
/// Known to the player and the owners from <see cref="AnnouncedDay"/>'s plan time; 0 means nobody is told.
/// </summary>
public sealed record DemandEventEntry
{
    /// <summary>The event's id.</summary>
    public required string Id { get; init; }

    /// <summary>Its name in causes and the feed, such as "Heatwave".</summary>
    public required string Name { get; init; }

    /// <summary>What kind of event it is.</summary>
    public required DemandEventKind Kind { get; init; }

    /// <summary>The first scenario day it applies to, from 1.</summary>
    public required int FromDay { get; init; }

    /// <summary>The last scenario day it applies to.</summary>
    public required int ToDay { get; init; }

    /// <summary>The lines it affects; empty for all.</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>The stores it affects; empty for all.</summary>
    public IReadOnlyList<string> Stores { get; init; } = [];

    /// <summary>Demand is multiplied by this.</summary>
    public required double Factor { get; init; }

    /// <summary>The day, from 1, from whose plan time it is known; 0 if it comes as a surprise.</summary>
    public int AnnouncedDay { get; init; }
}
