using GemberMarket.Core.Fleet;

namespace GemberMarket.Core.Content;

/// <summary>One vehicle type.</summary>
public sealed record VehicleTypeEntry
{
    /// <summary>The vehicle type's id.</summary>
    public required string Id { get; init; }

    /// <summary>The name shown in the game.</summary>
    public required string Name { get; init; }

    /// <summary>S, M or L, which access rules check.</summary>
    public required SizeClass Size { get; init; }

    /// <summary>Electric vehicles are zero-emission and quiet.</summary>
    public required PowerType Power { get; init; }
}
