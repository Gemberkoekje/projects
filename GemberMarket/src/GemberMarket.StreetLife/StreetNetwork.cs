using GemberMarket.Core.Map;

namespace GemberMarket.StreetLife;

/// <summary>
/// Where cars, cyclists and people can go: lanes, bike lanes and pavements from the map's segments, and the turns,
/// corners and crossings that join them at the junctions. It keeps to the map's one-way streets and lanes.
/// </summary>
public sealed class StreetNetwork
{
    internal StreetNetwork(RoadMap map, IReadOnlyList<Way> ways, IReadOnlyList<Junction> junctions)
    {
        Map = map;
        Ways = ways;
        Junctions = junctions;
    }

    /// <summary>The map it was made from.</summary>
    public RoadMap Map { get; }

    /// <summary>Every way, by its index.</summary>
    public IReadOnlyList<Way> Ways { get; }

    /// <summary>Every junction, by its index.</summary>
    public IReadOnlyList<Junction> Junctions { get; }

    /// <summary>Works out the network of a part of a map.</summary>
    /// <param name="map">The map.</param>
    /// <param name="segments">The segments to use, by index.</param>
    /// <param name="shapeOf">A segment's cross-section.</param>
    /// <param name="isFree">Whether a person can stand at a point, with so much room round them: nothing built or placed there, no water.</param>
    /// <returns>The network.</returns>
    public static StreetNetwork Create(RoadMap map, IEnumerable<int> segments, Func<int, StreetShape> shapeOf, Func<Vector2, float, bool> isFree)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(shapeOf);
        ArgumentNullException.ThrowIfNull(isFree);
        return new NetworkBuilder(map, [.. segments.Distinct().Order()], shapeOf, isFree).Build();
    }
}
