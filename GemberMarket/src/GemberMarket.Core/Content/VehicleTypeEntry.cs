using GemberMarket.Core.Fleet;
using GemberMarket.Core.Goods;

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

    /// <summary>The one temperature class it carries.</summary>
    public required TemperatureClass Temperature { get; init; }

    /// <summary>Capacity in roll cages.</summary>
    public required int Cages { get; init; }

    /// <summary>Range on a full charge, in kilometres; 0 for no limit (diesel).</summary>
    public int RangeKm { get; init; }

    /// <summary>What a vehicle costs per day, used or idle, in euros.</summary>
    public required decimal DayRate { get; init; }
}
