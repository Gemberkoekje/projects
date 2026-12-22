using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// The big bridges: a concrete deck on piers, and on the one over the wide river a steel arch on either side that the
/// deck hangs from. The deck follows its road's line; the road itself comes from the street builder.
/// </summary>
internal static class BigBridgeBuilder
{
    // The deck: its thickness at the edge and with its girders.
    private const float Edge = 0.75f;
    private const float Girder = 1.7f;

    // Everything that stands in the ground goes on to this height.
    private const float Bottom = -14;

    private static readonly Color Concrete = new(0.70f, 0.69f, 0.65f);
    private static readonly Color Steel = new(0.47f, 0.60f, 0.63f);
    private static readonly Color Railing = new(0.55f, 0.60f, 0.61f);
    private static readonly Color CyclePath = new(0.60f, 0.34f, 0.28f);

    /// <summary>Builds a bridge.</summary>
    /// <param name="mesh">Where it is added.</param>
    /// <param name="rule">The bridge.</param>
    /// <param name="roadHalf">Half the width of the road on it.</param>
    public static void Build(MeshBuilder mesh, BigBridgeRule rule, float roadHalf)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(rule);
        var line = new HeightLine(new Polyline(Landscape.ToPoints(rule.Line)), _ => 0);
        var half = (float)rule.Half;
        var length = line.Length;
        using (mesh.On(SurfaceKind.Stone))
        {
            EarthWorks.Beam(mesh, line, 0, length, -half, half, -Edge, 0.0f, Concrete);
            EarthWorks.Beam(mesh, line, 0, length, -half * 0.62f, half * 0.62f, -Girder, -Edge + 0.02f, Palette.Shade(Concrete, 0.92f));
            foreach (var side in new[] { -1f, 1f })
            {
                EarthWorks.Beam(mesh, line, 0, length, Math.Min(side * half, side * (half - 0.32f)), Math.Max(side * half, side * (half - 0.32f)), -0.05f, 0.26f, Palette.Shade(Concrete, 1.06f));
            }
        }

        if (rule.Kind == BigBridgeKind.SteelArch)
        {
            using (mesh.On(SurfaceKind.Asphalt))
            {
                EarthWorks.Strip(mesh, line, 0, length, roadHalf + 0.35f, half - 0.34f, 0.075f, CyclePath);
                EarthWorks.Strip(mesh, line, 0, length, -half + 0.34f, -roadHalf - 0.35f, 0.075f, CyclePath);
            }
        }

        BuildRailings(mesh, line, half - 0.16f);
        var (from, to) = rule.Arch.Count == 2 ? ((float)rule.Arch[0], (float)rule.Arch[1]) : (-1f, -1f);
        foreach (var at in PierPlaces(length, from, to, (float)rule.Piers))
        {
            Pier(mesh, line, at, half);
        }

        if (rule.Kind == BigBridgeKind.SteelArch)
        {
            BuildArch(mesh, line, from, to, half + 0.75f);
        }
    }

    // Piers at even distances over the parts of the bridge that an arch doesn't carry.
    private static IEnumerable<float> PierPlaces(float length, float from, float to, float every)
    {
        var parts = to > from ? new[] { (0f, from), (to, length) } : [(0f, length)];
        foreach (var (start, end) in parts)
        {
            var count = Math.Max(1, (int)MathF.Round((end - start) / every));
            for (var i = 1; i < count; i++)
            {
                yield return start + ((end - start) * i / count);
            }
        }
    }

    private static void Pier(MeshBuilder mesh, HeightLine line, float at, float half)
    {
        using var stone = mesh.On(SurfaceKind.Stone);
        var right = Polygons.To3(line.RightAt(at));
        var forward = line.DirectionAt(at);
        mesh.Box(line.At(at, 0, -Girder - 0.42f), right * (half * 0.78f), Vector3.Up * 0.46f, forward * 0.62f, Concrete, 0.08f);
        foreach (var side in new[] { -0.52f, 0.52f })
        {
            var middle = line.At(at, side * half);
            Vector3[] Ring(float y) => Enumerable.Range(0, 10).Select(i => middle + (Vector3.Up * y) + (right * (MathF.Cos(i * Mathf.Tau / 10) * 0.62f)) + (forward * (MathF.Sin(i * Mathf.Tau / 10) * 0.62f))).ToArray();
            EarthWorks.Loft(mesh, [Ring(Bottom), Ring(-Girder - 0.8f)], (_, _) => Concrete);
        }
    }

    private static void BuildRailings(MeshBuilder mesh, HeightLine line, float away)
    {
        foreach (var side in new[] { -away, away })
        {
            EarthWorks.Beam(mesh, line, 0, line.Length, side - 0.05f, side + 0.05f, 1.02f, 1.11f, Railing);
            EarthWorks.Beam(mesh, line, 0, line.Length, side - 0.025f, side + 0.025f, 0.62f, 0.67f, Railing);
            for (var at = 1f; at < line.Length; at += 2.4f)
            {
                mesh.Bar(line.At(at, side, 0.2f), line.At(at, side, 1.04f), 0.035f, Railing);
            }
        }
    }

    private static void BuildArch(MeshBuilder mesh, HeightLine deck, float from, float to, float away)
    {
        var span = to - from;
        var rise = span * 0.18f;
        float Height(float at)
        {
            var t = Math.Clamp((at - from) / span, 0, 1);
            return (4 * rise * t * (1 - t)) - 0.4f;
        }

        var arch = new HeightLine(deck.Line, Height);
        var panels = Math.Max(6, (int)MathF.Round(span / 6.5f));
        foreach (var side in new[] { -away, away })
        {
            EarthWorks.Beam(mesh, arch, from, to, side - 0.48f, side + 0.48f, -0.72f, 0.72f, Steel, span / panels / 2);
            EarthWorks.Beam(mesh, deck, from - 1, to + 1, side - 0.42f, side + 0.42f, -1.55f, 0.3f, Steel);
            for (var i = 1; i < panels; i++)
            {
                var at = from + (span * i / panels);
                if (Height(at) > 2.5f)
                {
                    mesh.Bar(deck.At(at, side, 0.2f), arch.At(at, side), 0.055f, Palette.Shade(Steel, 0.8f));
                }
            }
        }

        // Beams from rib to rib, and a zigzag between them, where a lorry fits under them.
        for (var i = 1; i < panels; i++)
        {
            var (at, next) = (from + (span * i / panels), from + (span * (i + 1) / panels));
            if (Height(at) < 7.5f)
            {
                continue;
            }

            mesh.Bar(arch.At(at, -away), arch.At(at, away), 0.3f, Steel);
            if (Height(next) > 7.5f)
            {
                var side = i % 2 == 0 ? away : -away;
                mesh.Bar(arch.At(at, -side), arch.At(next, side), 0.17f, Steel);
            }
        }

        using var stone = mesh.On(SurfaceKind.Stone);
        foreach (var at in new[] { from, to })
        {
            var right = Polygons.To3(deck.RightAt(at));
            var forward = deck.DirectionAt(at);
            mesh.Box(deck.At(at, 0, (Bottom - 1.6f) / 2), right * (away + 1), Vector3.Up * ((-1.6f - Bottom) / 2), forward * 1.5f, Concrete, 0.2f);
        }
    }
}
