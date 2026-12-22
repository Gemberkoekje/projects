using GemberMarket.Core.Map;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>An area of the region, cut into triangles once so that it can be filled again at every zoom.</summary>
public sealed class RegionShape
{
    private readonly int[] triangles;
    private readonly Vector2[] ring;

    /// <summary>A shape.</summary>
    /// <param name="outline">Its outline in metres, not closed.</param>
    /// <param name="name">What it is, for the message when the outline crosses itself.</param>
    public RegionShape(IReadOnlyList<MapPoint> outline, string name)
    {
        Points = MapView.Metres(outline);
        ring = [.. Points, Points[0]];
        triangles = Geometry2D.TriangulatePolygon(Points);
        if (triangles.Length == 0)
        {
            GD.PushWarning($"GemberMarket: the outline of {name} crosses itself and can't be filled.");
        }

        Bounds = new Rect2(Points[0], Vector2.Zero);
        foreach (var point in Points)
        {
            Bounds = Bounds.Expand(point);
        }
    }

    /// <summary>The outline, in metres.</summary>
    public Vector2[] Points { get; }

    /// <summary>The box round it, in metres.</summary>
    public Rect2 Bounds { get; }

    /// <summary>Fills the shape with a colour.</summary>
    /// <param name="canvas">What draws it, inside its <c>_Draw</c>.</param>
    /// <param name="view">Where the map is.</param>
    /// <param name="colour">The colour.</param>
    public void Fill(CanvasItem canvas, MapView view, Color colour)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (triangles.Length > 0)
        {
            RenderingServer.CanvasItemAddTriangleArray(canvas.GetCanvasItem(), triangles, view.ToScreen(Points), [colour]);
        }
    }

    /// <summary>Fills the shape with a texture.</summary>
    /// <param name="canvas">What draws it, inside its <c>_Draw</c>.</param>
    /// <param name="view">Where the map is.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="across">The part of the map the texture covers once, in metres.</param>
    /// <param name="tint">A colour over the texture.</param>
    public void Fill(CanvasItem canvas, MapView view, Texture2D texture, Rect2 across, Color tint)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(texture);
        if (triangles.Length > 0)
        {
            var uvs = Points.Select(p => (p - across.Position) / across.Size).ToArray();
            RenderingServer.CanvasItemAddTriangleArray(canvas.GetCanvasItem(), triangles, view.ToScreen(Points), [tint], uvs, null, null, texture.GetRid());
        }
    }

    /// <summary>Draws the outline.</summary>
    /// <param name="canvas">What draws it, inside its <c>_Draw</c>.</param>
    /// <param name="view">Where the map is.</param>
    /// <param name="colour">The colour.</param>
    /// <param name="width">Pixels.</param>
    public void Outline(CanvasItem canvas, MapView view, Color colour, float width)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.DrawPolyline(view.ToScreen(ring), colour, width, true);
    }
}
