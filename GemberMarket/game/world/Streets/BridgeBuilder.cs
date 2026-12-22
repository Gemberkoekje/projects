using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// A brick bridge: the deck and its spandrel walls as one solid with elliptical arches cut into its sides,
/// a stone string course along the deck edge, parapets with stone copings and end posts.
/// </summary>
internal static class BridgeBuilder
{
    /// <summary>Adds a bridge's structure; the carriageway on top comes from the road builder.</summary>
    public static void Build(MeshBuilder mesh, BridgeSpan span, StreetRules rules, Color pavement)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(span);
        ArgumentNullException.ThrowIfNull(rules);
        var bridge = rules.Bridge;
        var brick = Palette.Parse(bridge.Brick);
        var stone = Palette.Parse(bridge.Stone);
        var frame = FacadeFrame.Along(Polygons.To3(span.Start), Polygons.To3(span.End));
        var length = span.Length;
        var half = span.HalfWidth;
        var bottom = (float)rules.Water.Level - 0.6f;
        var top = Layers.BridgeTop;

        using (mesh.On(SurfaceKind.Brick))
        {
            mesh.Extrude(frame, SideOutline(span, bridge, bottom, top), -half, half, brick);
        }

        using (mesh.On(SurfaceKind.Slab))
        {
            mesh.Quad(frame.At(0, Layers.BridgeDeck, -half), frame.At(length, Layers.BridgeDeck, -half), frame.At(length, Layers.BridgeDeck, half), frame.At(0, Layers.BridgeDeck, half), pavement, Vector3.Up);
        }

        var parapetHeight = (float)bridge.ParapetHeight;
        var parapetWidth = (float)bridge.ParapetWidth;
        var from = Math.Max(0, span.WaterFrom - 1.2f);
        var to = Math.Min(length, span.WaterTo + 1.2f);
        foreach (var side in new[] { -1f, 1f })
        {
            var inner = side * (half - parapetWidth);
            var outer = side * half;
            using var stoneWork = mesh.On(SurfaceKind.Stone);
            mesh.Box(frame, 0, length, -0.35f, top + 0.004f, Math.Min(outer - (side * 0.02f), outer + (side * 0.08f)), Math.Max(outer - (side * 0.02f), outer + (side * 0.08f)), stone);
            using (mesh.On(SurfaceKind.Brick))
            {
                mesh.Box(frame, from, to, top, parapetHeight, Math.Min(inner, outer), Math.Max(inner, outer), brick, 0.04f);
            }

            mesh.Box(frame, from - 0.08f, to + 0.08f, parapetHeight, parapetHeight + 0.12f, Math.Min(inner, outer) - 0.06f, Math.Max(inner, outer) + 0.06f, stone, 0.03f);
            foreach (var end in new[] { from, to })
            {
                var centre = side * (half - (parapetWidth / 2));
                using (mesh.On(SurfaceKind.Brick))
                {
                    mesh.Box(frame, end - 0.35f, end + 0.35f, top, parapetHeight + 0.3f, centre - 0.35f, centre + 0.35f, brick, 0.05f);
                }

                mesh.Box(frame, end - 0.42f, end + 0.42f, parapetHeight + 0.3f, parapetHeight + 0.42f, centre - 0.42f, centre + 0.42f, stone, 0.04f);
            }
        }
    }

    // The bridge's side seen from the water: a band from below the water to the deck, with arches cut from below.
    private static Vector2[] SideOutline(BridgeSpan span, BridgeRules bridge, float bottom, float top)
    {
        var water = span.WaterTo - span.WaterFrom;
        var pier = (float)bridge.Pier;
        var arches = Math.Max(1, (int)Math.Ceiling((water + pier) / ((float)bridge.MaxArch + pier)));
        var arch = (water - ((arches - 1) * pier)) / arches;
        var crown = top - 0.55f;
        var outline = new List<Vector2> { new(0, bottom) };
        for (var k = 0; k < arches && crown - bottom > 0.3f && arch > 1; k++)
        {
            var left = span.WaterFrom + (k * (arch + pier));
            var centre = left + (arch / 2);
            for (var i = 0; i <= 16; i++)
            {
                var angle = Math.PI * (1 - (i / 16.0));
                outline.Add(new Vector2(centre + ((float)Math.Cos(angle) * arch / 2), bottom + ((float)Math.Sin(angle) * (crown - bottom))));
            }
        }

        outline.Add(new Vector2(span.Length, bottom));
        outline.Add(new Vector2(span.Length, top));
        outline.Add(new Vector2(0, top));
        return outline.ToArray();
    }
}
