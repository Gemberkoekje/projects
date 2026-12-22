using GemberMarket.Core.Map;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>How the flat map lies on the screen: pixels per metre, and where the map's origin is.</summary>
/// <param name="Scale">Pixels per metre.</param>
/// <param name="Origin">The screen position of the map's (0, 0).</param>
public readonly record struct MapView(float Scale, Vector2 Origin)
{
    // Roads and markers are at their full size on the area in play and get thinner as the view zooms out, slower than
    // the map itself, so the whole region doesn't clog up.
    private const float FullSizeScale = 0.075f;
    private const float SmallestSize = 0.4f;

    /// <summary>How large roads and markers are drawn, 1 being their size on the area in play.</summary>
    public float MarkSize => Math.Clamp(MathF.Pow(Scale / FullSizeScale, 0.7f), SmallestSize, 1f);

    /// <summary>Whether there is room for the names of stores and villages.</summary>
    public bool Detailed => Scale >= 0.045f;

    /// <summary>A point of the map on the screen.</summary>
    /// <param name="metres">The point, in metres.</param>
    /// <returns>Its place on the screen.</returns>
    public Vector2 ToScreen(Vector2 metres) => (metres * Scale) + Origin;

    /// <summary>A rectangle of the map on the screen.</summary>
    /// <param name="metres">The rectangle, in metres.</param>
    /// <returns>Its place on the screen.</returns>
    public Rect2 ToScreen(Rect2 metres) => new(ToScreen(metres.Position), metres.Size * Scale);

    /// <summary>A line of the map on the screen.</summary>
    /// <param name="metres">The points, in metres.</param>
    /// <returns>The points on the screen.</returns>
    public Vector2[] ToScreen(Vector2[] metres)
    {
        ArgumentNullException.ThrowIfNull(metres);
        var points = new Vector2[metres.Length];
        for (var i = 0; i < points.Length; i++)
        {
            points[i] = ToScreen(metres[i]);
        }

        return points;
    }

    /// <summary>A point of the screen on the map.</summary>
    /// <param name="screen">The point on the screen.</param>
    /// <returns>Metres.</returns>
    public Vector2 ToMap(Vector2 screen) => (screen - Origin) / Scale;

    /// <summary>A map point as Godot's vector, in metres.</summary>
    /// <param name="point">The point.</param>
    /// <returns>The vector.</returns>
    public static Vector2 Metres(MapPoint point) => new((float)point.X, (float)point.Y);

    /// <summary>Map points as Godot's vectors, in metres.</summary>
    /// <param name="points">The points.</param>
    /// <returns>The vectors.</returns>
    public static Vector2[] Metres(IReadOnlyList<MapPoint> points) => points.Select(Metres).ToArray();
}
