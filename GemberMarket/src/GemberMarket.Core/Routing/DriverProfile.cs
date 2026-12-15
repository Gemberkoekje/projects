using GemberMarket.Core.Content;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Map;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Routing;

/// <summary>
/// One driver at the wheel of one vehicle (BUILD_BRIEF §6.4): how they weigh risk, the roads they know, the
/// vehicle's access class and what they know about today's traffic.
/// </summary>
public sealed class DriverProfile
{
    private readonly bool[] knownSegments;

    private DriverProfile(
        DriverEntry driver, VehicleClass vehicle, ArchetypeBalance archetype, double unknownRoadPenalty, bool[] knownSegments, TrafficKnowledge knowledge)
    {
        Driver = driver;
        Vehicle = vehicle;
        SpreadWeight = archetype.SpreadWeight;
        UnknownRoadPenalty = unknownRoadPenalty;
        Knowledge = knowledge;
        this.knownSegments = knownSegments;
    }

    /// <summary>The driver's content entry.</summary>
    public DriverEntry Driver { get; }

    /// <summary>The vehicle's size and power, which access rules check.</summary>
    public VehicleClass Vehicle { get; }

    /// <summary>λ: how much of the gap between typical and worst case a route's cost adds.</summary>
    public double SpreadWeight { get; }

    /// <summary>The cost factor on roads the driver doesn't know.</summary>
    public double UnknownRoadPenalty { get; }

    /// <summary>What the driver knows of today's traffic.</summary>
    public TrafficKnowledge Knowledge { get; }

    /// <summary>A driver in a vehicle, knowing nothing of today's traffic yet.</summary>
    /// <param name="map">The map.</param>
    /// <param name="content">The traffic content.</param>
    /// <param name="driver">The driver.</param>
    /// <param name="vehicle">The vehicle's class.</param>
    /// <returns>The profile.</returns>
    public static DriverProfile Create(RoadMap map, TrafficContent content, DriverEntry driver, VehicleClass vehicle)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(driver);
        return Create(map, content, driver, vehicle, NewKnowledge(map, content, driver));
    }

    /// <summary>
    /// A driver in a vehicle with knowledge they already have: the game session keeps one per driver per day, shared by
    /// every vehicle they drive that day.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="content">The traffic content.</param>
    /// <param name="driver">The driver.</param>
    /// <param name="vehicle">The vehicle's class.</param>
    /// <param name="knowledge">What the driver knows of today's traffic.</param>
    /// <returns>The profile.</returns>
    public static DriverProfile Create(RoadMap map, TrafficContent content, DriverEntry driver, VehicleClass vehicle, TrafficKnowledge knowledge)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(knowledge);
        var known = new bool[map.SegmentCount];
        for (var s = 0; s < map.SegmentCount; s++)
        {
            var segment = map.Segment(s);
            known[s] = segment.RoadType is RoadType.Motorway or RoadType.MainRoad
                || driver.KnownRoads.Contains(segment.Name, StringComparer.Ordinal);
        }

        return new DriverProfile(driver, vehicle, content.Archetype(driver.Archetype), content.Balance.Routing.UnknownRoadPenalty, known, knowledge);
    }

    /// <summary>What a driver knows at the start of a day: rush hour if their archetype does, and nothing else yet.</summary>
    /// <param name="map">The map.</param>
    /// <param name="content">The traffic content.</param>
    /// <param name="driver">The driver.</param>
    /// <returns>Fresh knowledge.</returns>
    public static TrafficKnowledge NewKnowledge(RoadMap map, TrafficContent content, DriverEntry driver)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(driver);
        return new TrafficKnowledge(map.SegmentCount, content.Archetype(driver.Archetype).KnowsRushHour);
    }

    /// <summary>Whether the driver knows a segment's road: every driver knows the motorway and main roads.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>True when known.</returns>
    public bool Knows(int segment) => knownSegments[segment];
}
