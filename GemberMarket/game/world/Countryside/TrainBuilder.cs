using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// The trains: electric ones of a design of our own, yellow with a blue band at the windows and a sloping nose at either
/// end. Each carriage is a node of its own that follows the line on its two bogies.
/// </summary>
internal static class TrainBuilder
{
    private const float HalfLength = 13;
    private const float ToBogie = 9;
    private const float Nose = 3.6f;

    private static readonly Color Yellow = new(0.93f, 0.72f, 0.14f);
    private static readonly Color Blue = new(0.13f, 0.22f, 0.42f);
    private static readonly Color Skirt = new(0.30f, 0.31f, 0.33f);
    private static readonly Color Roof = new(0.62f, 0.63f, 0.63f);
    private static readonly Color Dark = new(0.10f, 0.11f, 0.13f);
    private static readonly Color Pane = new(0.16f, 0.20f, 0.24f);

    // Half the outline of a carriage from the skirt to the middle of its roof: away from the middle, and above the rails.
    private static readonly (float Away, float Up)[] Outline = [(1.26f, 0.38f), (1.42f, 0.80f), (1.45f, 1.62f), (1.44f, 2.62f), (1.39f, 3.12f), (1.12f, 3.62f), (0.55f, 3.86f)];

    // The faces of that outline, from the left skirt over the roof to the right one.
    private static readonly Color[] Faces = [Skirt, Yellow, Blue, Yellow, Yellow, Roof, Roof, Roof, Yellow, Yellow, Blue, Yellow, Skirt];

    /// <summary>Builds a train and has it run.</summary>
    /// <param name="parent">The node to add it to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="run">Where it is, by the time.</param>
    /// <param name="moving">The moving scenery.</param>
    public static void Build(Node3D parent, WorldMaterials materials, TrainRun run, MovingScenery moving)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(moving);
        var cars = new List<Node3D>();
        for (var i = 0; i < run.Rule.Cars; i++)
        {
            var car = new Node3D { Name = $"Carriage {i + 1}" };
            var mesh = new MeshBuilder();
            Carriage(mesh, i == 0, i == run.Rule.Cars - 1, i % 3 == 1);
            Neighbourhood.AddMesh(car, "Body", [(mesh, materials.Opaque)], true);
            parent.AddChild(car);
            cars.Add(car);
        }

        moving.Add(time =>
        {
            var front = run.Front(time);
            for (var i = 0; i < cars.Count; i++)
            {
                Move(cars[i], run, front - (i * TrainRun.CarLength) - (TrainRun.CarLength / 2));
            }
        });
    }

    private static void Move(Node3D car, TrainRun run, float middle)
    {
        car.Visible = middle > HalfLength + 1 && middle < run.Line.Length - HalfLength - 1;
        if (!car.Visible)
        {
            return;
        }

        float Along(float at) => run.Rule.Backwards ? run.Line.Length - at : at;
        var (rear, front) = (run.Line.At(Along(middle - ToBogie), run.Side), run.Line.At(Along(middle + ToBogie), run.Side));
        car.Transform = RailwayBuilder.Facing((front - rear).Normalized(), (rear + front) / 2);
    }

    // X is the way it goes; the origin is halfway, at the height of the rails.
    private static void Carriage(MeshBuilder mesh, bool first, bool last, bool pantograph)
    {
        var rings = new List<Vector3[]>();
        void Taper(float end)
        {
            foreach (var (into, wide, high) in new[] { (Nose, 0.70f, 0.40f), (2.75f, 0.86f, 0.62f), (1.45f, 0.96f, 0.91f), (0.55f, 0.99f, 0.985f) })
            {
                rings.Add(Ring(end * (HalfLength - Nose + into), wide, high));
            }
        }

        if (last)
        {
            Taper(-1);
        }

        rings.Add(Ring(last ? -HalfLength + Nose : -HalfLength, 1, 1));
        rings.Add(Ring(first ? HalfLength - Nose : HalfLength, 1, 1));
        if (first)
        {
            var before = rings.Count;
            Taper(1);
            rings.Reverse(before, rings.Count - before);
        }

        // On the nose the windscreen lies on the part that slopes most, over the whole width.
        Color At(int ring, int face)
        {
            var from = Math.Abs(rings[ring][0].X);
            var to = Math.Abs(rings[ring + 1][0].X);
            var screen = Math.Min(from, to) > HalfLength - Nose + 1 && Math.Max(from, to) < HalfLength - Nose + 2.8f;
            return screen && face is >= 3 and <= 9 ? Dark : Faces[face];
        }

        EarthWorks.Loft(mesh, rings, At, false);
        foreach (var (ring, facing) in new[] { (rings[0], Vector3.Left), (rings[^1], Vector3.Right) })
        {
            var middle = ring.Aggregate(Vector3.Zero, (sum, p) => sum + p) / ring.Length;
            var end = (facing == Vector3.Right && first) || (facing == Vector3.Left && last) ? Yellow : Dark;
            for (var i = 0; i < ring.Length; i++)
            {
                mesh.Triangle(middle, ring[i], ring[(i + 1) % ring.Length], end, facing);
            }
        }

        Windows(mesh, last ? -HalfLength + Nose : -HalfLength, first ? HalfLength - Nose : HalfLength);
        foreach (var bogie in new[] { -ToBogie, ToBogie })
        {
            mesh.Box(new Vector3(bogie, 0.55f, 0), new Vector3(1.55f, 0, 0), Vector3.Up * 0.22f, new Vector3(0, 0, 1.12f), Dark, 0.05f);
            foreach (var axle in new[] { -1.2f, 1.2f })
            {
                mesh.Box(new Vector3(bogie + axle, 0.44f, 0), new Vector3(0.42f, 0, 0), Vector3.Up * 0.42f, new Vector3(0, 0, 0.82f), Dark, 0.16f);
            }
        }

        // What stands on the roof, and the lights at the ends.
        foreach (var x in new[] { -6.5f, 2.5f })
        {
            mesh.Box(new Vector3(x, 3.96f, 0), new Vector3(1.9f, 0, 0), Vector3.Up * 0.14f, new Vector3(0, 0, 0.72f), Palette.Shade(Roof, 0.86f), 0.05f);
        }

        if (pantograph)
        {
            var top = new Vector3(8.6f, RailwayBuilder.WireHeight - 0.05f, 0);
            mesh.Bar(new Vector3(8.6f, 3.9f, 0), new Vector3(7.5f, 4.75f, 0), 0.05f, Dark);
            mesh.Bar(new Vector3(7.5f, 4.75f, 0), top, 0.04f, Dark);
            mesh.Box(top, new Vector3(0.13f, 0, 0), Vector3.Up * 0.03f, new Vector3(0, 0, 0.8f), Dark);
        }

        if (first)
        {
            Lamps(mesh, HalfLength, new Color(1, 0.98f, 0.88f));
        }

        if (last)
        {
            Lamps(mesh, -HalfLength, new Color(0.75f, 0.10f, 0.07f));
        }
    }

    private static Vector3[] Ring(float x, float wide, float high)
    {
        Vector3 At((float Away, float Up) p, float side) => new(x, 0.38f + ((p.Up - 0.38f) * high), p.Away * wide * side);
        return [.. Outline.Select(p => At(p, -1)), .. Outline.Reverse().Select(p => At(p, 1))];
    }

    private static void Windows(MeshBuilder mesh, float from, float to)
    {
        foreach (var side in new[] { -1f, 1f })
        {
            const float every = 2.1f;
            var count = (int)((to - from - 0.6f) / every);
            var start = ((from + to) / 2) - (count * every / 2);
            for (var i = 0; i < count; i++)
            {
                var x = start + ((i + 0.5f) * every);

                // Two pairs of doors to a carriage, a quarter of its length from either end.
                var door = i == count / 5 || i == count - 1 - (count / 5);
                var (low, high, half) = door ? (0.86f, 2.72f, 0.62f) : (1.72f, 2.52f, 0.86f);
                mesh.Box(new Vector3(x, (low + high) / 2, side * 1.435f), new Vector3(half, 0, 0), Vector3.Up * ((high - low) / 2), new Vector3(0, 0, 0.03f), door ? Palette.Shade(Yellow, 0.82f) : Pane);
                if (door)
                {
                    foreach (var leaf in new[] { -0.31f, 0.31f })
                    {
                        mesh.Box(new Vector3(x + leaf, 2.05f, side * 1.455f), new Vector3(0.2f, 0, 0), Vector3.Up * 0.45f, new Vector3(0, 0, 0.02f), Pane);
                    }
                }
            }
        }
    }

    private static void Lamps(MeshBuilder mesh, float x, Color colour)
    {
        foreach (var side in new[] { -0.62f, 0.62f })
        {
            mesh.Box(new Vector3(x, 1.12f, side), new Vector3(0.05f, 0, 0), Vector3.Up * 0.10f, new Vector3(0, 0, 0.17f), colour, 0.02f);
        }

        mesh.Box(new Vector3(x - (Math.Sign(x) * 0.1f), 0.72f, 0), new Vector3(0.2f, 0, 0), Vector3.Up * 0.17f, new Vector3(0, 0, 0.72f), Skirt, 0.05f);
    }
}
