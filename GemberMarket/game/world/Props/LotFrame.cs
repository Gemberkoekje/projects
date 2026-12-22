using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>A lot's middle and its two directions, to place things on it by metres.</summary>
/// <param name="Middle">The lot's middle.</param>
/// <param name="Outward">The unit direction to the nearest point of the street it faces.</param>
internal readonly record struct LotFrame(Vector2 Middle, Vector2 Outward)
{
    /// <summary>The unit direction along its front, to the right as seen from the street.</summary>
    public Vector2 Along => new(Outward.Y, -Outward.X);

    /// <summary>The frame of a lot.</summary>
    /// <exception cref="InvalidDataException">The map lacks the segment the lot faces.</exception>
    public static LotFrame Of(RoadMap map, MapLot lot)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(lot);
        if (!map.TryGetSegment(lot.Faces, out var faced))
        {
            throw new InvalidDataException($"Lot '{lot.Id}' faces segment '{lot.Faces}', which the map lacks.");
        }

        var middle = Polygons.Centre(Polygons.From(lot.Polygon));
        var street = new Polyline(map.CentreLine(faced).ToArray().Select(Polygons.From));
        return new LotFrame(middle, (street.PointAt(street.Project(middle)) - middle).Normalized());
    }

    /// <summary>The point some metres along the front and out towards the street.</summary>
    public Vector2 At(float along, float outward) => Middle + (Outward * outward) + (Along * along);
}
