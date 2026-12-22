using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Town gates, found from geometry like bridges: where a street leaves the built area for a bridge, a gatehouse with two
/// spired towers straddles it just outside the area's outline. It needs room between the outline and the bridge: where
/// the houses stand right on the quay, or there is no water to cross any more, the gate was taken down long ago.
/// </summary>
internal static class GateBuilder
{
    private const float Clearance = 0.6f;

    /// <summary>Builds every gate and returns their outlines.</summary>
    public static List<Vector2[]> Build(MeshBuilder opaque, MeshBuilder glass, MapSelection map, StreetRules rules, IReadOnlyList<BridgeSpan> bridges)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(bridges);
        var outlines = new List<Vector2[]>();
        var gate = rules.Gate;
        foreach (var segment in map.Segments.Where(s => bridges.Any(b => b.Segment == s)))
        {
            var line = segment.Line;
            foreach (var (crossing, outward) in Crossings(map.Core, line))
            {
                var point = line.PointAt(crossing);
                var room = bridges.Where(b => b.Segment == segment).Min(b => Math.Min(b.Start.DistanceTo(point), b.End.DistanceTo(point)));
                var at = crossing + (outward * (Clearance + ((float)gate.Depth / 2)));
                if (room < gate.Depth + rules.Bridge.Landing + (2 * Clearance) || at < 0 || at > line.Length)
                {
                    continue;
                }

                var direction = line.DirectionAt(at) * outward;
                outlines.Add(Gate(opaque, glass, line.PointAt(at), direction, RoadProfile.Of(segment.Record, rules), gate));
            }
        }

        return outlines;
    }

    // Where a line crosses a polygon's outline, and whether going on along the line leaves it (+1) or enters it (-1).
    private static List<(float At, float Outward)> Crossings(Vector2[] polygon, Polyline line)
    {
        var crossings = new List<(float, float)>();
        const float step = 0.5f;
        var inside = Polygons.Contains(polygon, line.PointAt(0));
        for (var s = step; s < line.Length + step; s += step)
        {
            var at = Math.Min(s, line.Length);
            var now = Polygons.Contains(polygon, line.PointAt(at));
            if (now != inside)
            {
                crossings.Add((at - (step / 2), inside ? 1 : -1));
                inside = now;
            }
        }

        return crossings;
    }

    private static Vector2[] Gate(MeshBuilder opaque, MeshBuilder glass, Vector2 centre2, Vector2 direction2, RoadProfile road, GateRules rules)
    {
        var brick = Palette.Parse(rules.Brick);
        var stone = Palette.Parse(rules.Stone);
        var roof = Palette.Parse(rules.Roof);
        var centre = Polygons.To3(centre2);
        var outward = new Vector3(direction2.X, 0, direction2.Y);
        var lateral = outward.Cross(Vector3.Up);
        var lateral2 = new Vector2(lateral.X, lateral.Z);
        var passage = Math.Max(3.6f, road.OuterHalf + 1.0f);
        var side = (float)rules.TowerSide;
        var towerHeight = (float)rules.TowerHeight;
        var depth = (float)rules.Depth;
        var passageHeight = (float)rules.PassageHeight;
        var blockHeight = (float)rules.BlockHeight;

        foreach (var s in new[] { -1f, 1f })
        {
            var tower2 = centre2 + (lateral2 * s * (passage + (side / 2)));
            var tower = Polygons.To3(tower2);
            var half = side / 2;
            Vector2[] square =
            [
                tower2 + (((-lateral2) - direction2) * half),
                tower2 + ((lateral2 - direction2) * half),
                tower2 + ((lateral2 + direction2) * half),
                tower2 + (((-lateral2) + direction2) * half),
            ];
            using (opaque.On(SurfaceKind.Brick))
            {
                opaque.Prism(square, -0.3f, towerHeight, 0.15f, brick, brick);
            }

            opaque.Box(tower + (Vector3.Up * (towerHeight - 0.2f)), lateral * (half + 0.2f), Vector3.Up * 0.24f, outward * (half + 0.2f), stone, 0.05f);
            using (opaque.On(SurfaceKind.Slate))
            {
                Shapes.Pyramid(opaque, tower + (Vector3.Up * (towerHeight + 0.04f)), lateral, outward, half + 0.15f, (float)rules.Spire, roof);
            }

            foreach (var face in new[] { -1f, 1f })
            {
                var frame = FacadeFrame.Facing(tower + (outward * face * half), outward * face, side);
                foreach (var v in new[] { towerHeight * 0.42f, towerHeight * 0.68f })
                {
                    Openings.Window(opaque, glass, frame, side / 2, v, 0.75f, 1.35f, stone, false);
                }
            }
        }

        var blockHalf = depth * 0.45f;
        using (opaque.On(SurfaceKind.Brick))
        {
            opaque.Box(centre + (Vector3.Up * ((passageHeight + blockHeight) / 2)), lateral * (passage + 0.3f), Vector3.Up * ((blockHeight - passageHeight) / 2), outward * blockHalf, brick, 0.1f);
        }

        var rise = (blockHalf + 0.35f) * (float)Math.Tan(Mathf.DegToRad(50));
        using (opaque.On(SurfaceKind.Slate))
        {
            Shapes.PitchedRoof(opaque, centre, lateral, passage + 0.3f, outward, blockHalf + 0.35f, blockHeight, blockHeight + rise, roof, brick);
        }

        foreach (var face in new[] { -1f, 1f })
        {
            var frame = FacadeFrame.Facing(centre + (outward * face * blockHalf), outward * face, 2 * passage);
            opaque.Box(frame, 0.2f, (2 * passage) - 0.2f, passageHeight, passageHeight + 0.45f, 0, 0.1f, stone, 0.03f);
            opaque.Box(frame, 0.2f, (2 * passage) - 0.2f, blockHeight - 0.35f, blockHeight, 0, 0.14f, stone, 0.03f);
            foreach (var u in new[] { passage * 0.5f, passage * 1.5f })
            {
                Openings.Window(opaque, glass, frame, u, passageHeight + 1.2f, 1.0f, 1.7f, stone, true);
            }
        }

        var reach = passage + side;
        var along = Math.Max(side, depth) / 2;
        return
        [
            centre2 - (lateral2 * reach) - (direction2 * along),
            centre2 + (lateral2 * reach) - (direction2 * along),
            centre2 + (lateral2 * reach) + (direction2 * along),
            centre2 - (lateral2 * reach) + (direction2 * along),
        ];
    }
}
