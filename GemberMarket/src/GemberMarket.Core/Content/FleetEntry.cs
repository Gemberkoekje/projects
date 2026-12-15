namespace GemberMarket.Core.Content;

/// <summary>A vehicle in a scenario's fleet.</summary>
public sealed record FleetEntry
{
    /// <summary>The vehicle's id within the scenario, such as <c>van-1</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Its name on the timeline.</summary>
    public required string Name { get; init; }

    /// <summary>Its vehicle type's id in <c>vehicleTypes.json</c>.</summary>
    public required string Type { get; init; }
}
