using GemberMarket.Core.Staff;

namespace GemberMarket.Core.Content;

/// <summary>One driver.</summary>
public sealed record DriverEntry
{
    /// <summary>The driver's id.</summary>
    public required string Id { get; init; }

    /// <summary>The full name; notes use the first word.</summary>
    public required string Name { get; init; }

    /// <summary>How they choose roads (BUILD_BRIEF §6.4).</summary>
    public required DriverArchetype Archetype { get; init; }

    /// <summary>The station they listen to while driving.</summary>
    public required RadioStation Radio { get; init; }

    /// <summary>Street names the driver knows beyond the motorway and main roads, which every driver knows.</summary>
    public IReadOnlyList<string> KnownRoads { get; init; } = [];

    /// <summary>Stores the driver knows, where they unload faster.</summary>
    public IReadOnlyList<string> KnownStores { get; init; } = [];
}
