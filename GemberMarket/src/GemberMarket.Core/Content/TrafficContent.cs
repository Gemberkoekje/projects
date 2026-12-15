using GemberMarket.Core.Map;
using GemberMarket.Core.Staff;

namespace GemberMarket.Core.Content;

/// <summary>
/// The content S1's traffic, routing and radio read, loaded and checked together by
/// <see cref="TrafficContentLoader"/>: road types and curves, the balance numbers, drivers, vehicle types
/// and the text templates for driver notes and radio bulletins.
/// </summary>
public sealed record TrafficContent
{
    /// <summary>roadTypes.json: base speeds, congestion curves and the trip-variation shape.</summary>
    public required RoadTypesFile RoadTypes { get; init; }

    /// <summary>balance.json.</summary>
    public required BalanceFile Balance { get; init; }

    /// <summary>drivers.json.</summary>
    public required DriversFile Drivers { get; init; }

    /// <summary>vehicleTypes.json.</summary>
    public required VehicleTypesFile VehicleTypes { get; init; }

    /// <summary>text/driverNotes.json.</summary>
    public required DriverNotesFile DriverNotes { get; init; }

    /// <summary>text/radio.json.</summary>
    public required RadioTextsFile Radio { get; init; }

    /// <summary>A road type's entry; validation guarantees one per road type.</summary>
    /// <param name="type">The road type.</param>
    /// <returns>Its entry.</returns>
    public RoadTypeEntry RoadType(RoadType type) =>
        RoadTypes.RoadTypes.FirstOrDefault(r => r.Type == type)
        ?? throw new KeyNotFoundException($"roadTypes.json has no entry for {type}.");

    /// <summary>A congestion curve by id.</summary>
    /// <param name="id">The curve's id.</param>
    /// <returns>The curve.</returns>
    public CongestionCurve Curve(string id) =>
        RoadTypes.Curves.FirstOrDefault(c => c.Id == id)
        ?? throw new KeyNotFoundException($"roadTypes.json has no curve '{id}'.");

    /// <summary>A driver by id.</summary>
    /// <param name="id">The driver's id.</param>
    /// <returns>The driver.</returns>
    public DriverEntry Driver(string id) =>
        Drivers.Drivers.FirstOrDefault(d => d.Id == id)
        ?? throw new KeyNotFoundException($"drivers.json has no driver '{id}'.");

    /// <summary>A vehicle type by id.</summary>
    /// <param name="id">The vehicle type's id.</param>
    /// <returns>The vehicle type.</returns>
    public VehicleTypeEntry VehicleType(string id) =>
        VehicleTypes.VehicleTypes.FirstOrDefault(v => v.Id == id)
        ?? throw new KeyNotFoundException($"vehicleTypes.json has no vehicle type '{id}'.");

    /// <summary>An archetype's routing numbers; validation guarantees one per archetype.</summary>
    /// <param name="archetype">The archetype.</param>
    /// <returns>Its numbers.</returns>
    public ArchetypeBalance Archetype(DriverArchetype archetype) =>
        Balance.Routing.Archetypes.FirstOrDefault(a => a.Archetype == archetype)
        ?? throw new KeyNotFoundException($"balance.json has no routing entry for {archetype}.");
}
