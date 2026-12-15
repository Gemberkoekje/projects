namespace GemberMarket.Core.Content;

/// <summary>content/vehicleTypes.json: the vehicle types (BUILD_BRIEF §6.7). S1 has what access rules need; S2 adds capacity, range and costs.</summary>
public sealed record VehicleTypesFile
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>Every vehicle type.</summary>
    public required IReadOnlyList<VehicleTypeEntry> VehicleTypes { get; init; }
}
