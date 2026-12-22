using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>What stands high over the country: windmills with turning sails, wind turbines and a lighthouse.</summary>
internal static class LandmarkBuilder
{
    // Radians a second.
    private const double SailSpeed = 0.95;
    private const double RotorSpeed = 1.15;

    private static readonly Color Thatch = new(0.36f, 0.30f, 0.22f);
    private static readonly Color DutchGreen = new(0.13f, 0.27f, 0.20f);
    private static readonly Color White = new(0.92f, 0.92f, 0.89f);
    private static readonly Color Red = new(0.66f, 0.13f, 0.10f);

    /// <summary>Builds an octagonal polder mill, its sails towards +X of its place.</summary>
    /// <param name="parent">The node to add it to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="at">Its middle on the ground.</param>
    /// <param name="turn">The way it faces, in radians on the map.</param>
    /// <param name="moving">The moving scenery.</param>
    public static void Mill(Node3D parent, WorldMaterials materials, Vector3 at, float turn, MovingScenery moving)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(moving);
        var mill = Stand(parent, "Mill", at, turn);
        var body = new MeshBuilder();
        var brick = new Color(0.55f, 0.29f, 0.21f);
        using (body.On(SurfaceKind.Brick))
        {
            EarthWorks.Loft(body, [Ring(8, 5.0f, -0.3f), Ring(8, 4.85f, 2.3f)], (_, _) => brick);
        }

        // The thatched body, a little hollow like all of them.
        using (body.On(SurfaceKind.Wood))
        {
            EarthWorks.Loft(body, [Ring(8, 5.25f, 2.2f), Ring(8, 4.1f, 5.6f), Ring(8, 3.3f, 9.4f), Ring(8, 2.85f, 12.6f)], (_, face) => Palette.Shade(Thatch, face % 2 == 0 ? 1 : 0.94f));
            EarthWorks.Loft(body, [Ring(8, 5.25f, 2.2f), Ring(8, 4.8f, 2.15f)], (_, _) => Palette.Shade(Thatch, 0.7f));
        }

        body.Box(new Vector3(0, 12.7f, 0), new Vector3(2.9f, 0, 0), Vector3.Up * 0.14f, new Vector3(0, 0, 2.9f), DutchGreen, 0.3f);

        // The cap: a boat upside down, higher at the sails.
        using (body.On(SurfaceKind.Wood))
        {
            Vector3[] Rib(float x, float half, float top) => [new(x, 12.8f, -half), new(x, 12.8f + ((top - 12.8f) * 0.62f), -half * 0.78f), new(x, top, 0), new(x, 12.8f + ((top - 12.8f) * 0.62f), half * 0.78f), new(x, 12.8f, half)];
            var ribs = new List<Vector3[]> { Rib(-3.5f, 1.1f, 13.9f), Rib(-2.4f, 2.4f, 15.1f), Rib(0.6f, 2.75f, 15.9f), Rib(2.9f, 1.75f, 15.6f) };
            EarthWorks.Loft(body, ribs, (_, _) => Palette.Shade(Thatch, 0.92f), false);
            foreach (var (rib, facing) in new[] { (ribs[0], Vector3.Left), (ribs[^1], Vector3.Right) })
            {
                body.Quad(rib[0], rib[1], rib[3], rib[4], DutchGreen, facing);
                body.Triangle(rib[1], rib[2], rib[3], DutchGreen, facing);
            }
        }

        // The tail that turns the cap to the wind.
        body.Bar(new Vector3(-3.2f, 13.4f, 0), new Vector3(-7.9f, 0.6f, 0), 0.16f, DutchGreen);
        foreach (var side in new[] { -1f, 1f })
        {
            body.Bar(new Vector3(-1.2f, 13.0f, side * 4.3f), new Vector3(-7.7f, 1.3f, side * 0.1f), 0.10f, DutchGreen);
            body.Bar(new Vector3(-1.2f, 13.0f, side * 1.8f), new Vector3(-1.2f, 13.0f, side * 4.3f), 0.11f, DutchGreen);
        }

        // A door and windows with white frames, on the sides that show.
        foreach (var (angle, high, tall, door) in new[] { (0f, 0.95f, 1.15f, true), (0f, 6.4f, 0.55f, false), (0f, 9.6f, 0.45f, false), (Mathf.Pi / 2, 6.0f, 0.5f, false), (-Mathf.Pi / 2, 6.0f, 0.5f, false), (Mathf.Pi, 0.95f, 1.15f, true), (Mathf.Pi, 7.0f, 0.5f, false) })
        {
            var way = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            var side = way.Cross(Vector3.Up);
            var away = high < 2 ? 4.60f : Mathf.Lerp(4.86f, 2.62f, (high - 2.2f) / 10.4f);
            body.Box((way * away) + (Vector3.Up * high), side * 0.62f, Vector3.Up * tall, way * 0.12f, White);
            body.Box((way * (away + 0.05f)) + (Vector3.Up * high), side * 0.48f, Vector3.Up * (tall - 0.14f), way * 0.12f, door ? DutchGreen : new Color(0.16f, 0.20f, 0.22f));
        }

        Neighbourhood.AddMesh(mill, "Body", [(body, materials.Opaque)], true);

        // The axle leans back a little, so the sails clear the body.
        var axle = new Node3D { Name = "Axle", Transform = new Transform3D(new Basis(new Vector3(0, 0, 1), Mathf.DegToRad(9)), new Vector3(3.6f, 14.2f, 0)) };
        mill.AddChild(axle);
        var sails = new MeshBuilder();
        sails.Bar(new Vector3(-1.6f, 0, 0), new Vector3(0.7f, 0, 0), 0.3f, Red);
        for (var i = 0; i < 4; i++)
        {
            Sail(sails, i * Mathf.Pi / 2);
        }

        Neighbourhood.AddMesh(axle, "Sails", [(sails, materials.Opaque)], true);
        var phase = StableRandom.For("mill", 0, $"{at.X:F0},{at.Z:F0}").Range(0, Mathf.Tau);
        moving.Add(time => axle.GetChild<Node3D>(0).Rotation = new Vector3((float)(-(phase + (time * SailSpeed)) % Mathf.Tau), 0, 0));
    }

    /// <summary>Builds a wind turbine of about 80 m, its rotor towards +X of its place.</summary>
    /// <param name="parent">The node to add it to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="at">Its middle on the ground.</param>
    /// <param name="turn">The way it faces, in radians on the map.</param>
    /// <param name="moving">The moving scenery.</param>
    public static void Turbine(Node3D parent, WorldMaterials materials, Vector3 at, float turn, MovingScenery moving)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(moving);
        const float hub = 80;
        const float blade = 41;
        var turbine = Stand(parent, "Wind turbine", at, turn);
        var tower = new MeshBuilder();
        var paint = new Color(0.88f, 0.89f, 0.88f);
        EarthWorks.Loft(tower, [Ring(16, 2.3f, -0.5f), Ring(16, 2.2f, 9), Ring(16, 1.85f, 40), Ring(16, 1.3f, hub - 1.4f)], (ring, _) => ring == 0 ? new Color(0.55f, 0.66f, 0.55f) : paint);
        tower.Box(new Vector3(-1.4f, hub, 0), new Vector3(5.2f, 0, 0), Vector3.Up * 1.75f, new Vector3(0, 0, 1.7f), paint, 0.5f);
        Neighbourhood.AddMesh(turbine, "Tower", [(tower, materials.Opaque)], true);

        var rotor = new Node3D { Name = "Rotor", Position = new Vector3(5.0f, hub + 0.2f, 0) };
        turbine.AddChild(rotor);
        var blades = new MeshBuilder();
        Vector3[] Disc(float x, float radius) => Enumerable.Range(0, 12).Select(i => new Vector3(x, MathF.Cos(i * Mathf.Tau / 12) * radius, MathF.Sin(i * Mathf.Tau / 12) * radius)).ToArray();
        EarthWorks.Loft(blades, [Disc(-1.3f, 1.5f), Disc(0.4f, 1.4f), Disc(1.4f, 0.8f), Disc(1.8f, 0.05f)], (_, _) => paint);
        for (var i = 0; i < 3; i++)
        {
            var out3 = new Vector3(0, MathF.Cos(i * Mathf.Tau / 3), MathF.Sin(i * Mathf.Tau / 3));
            var side = Vector3.Right.Cross(out3);
            Vector3[] Rib(float away, float wide, float thick, float twist)
            {
                var chord = (side * MathF.Cos(twist)) + (Vector3.Right * MathF.Sin(twist));
                var flat = (Vector3.Right * MathF.Cos(twist)) - (side * MathF.Sin(twist));
                var middle = out3 * away;
                return [middle - (chord * wide * 0.35f), middle + (flat * thick), middle + (chord * wide * 0.65f), middle - (flat * thick)];
            }

            EarthWorks.Loft(blades, [Rib(0.8f, 1.5f, 0.75f, 0.5f), Rib(4, 2.1f, 0.6f, 0.42f), Rib(9, 3.3f, 0.36f, 0.25f), Rib(22, 2.1f, 0.2f, 0.1f), Rib(35, 1.2f, 0.1f, 0.03f), Rib(blade, 0.25f, 0.03f, 0)], (_, _) => paint);
        }

        Neighbourhood.AddMesh(rotor, "Blades", [(blades, materials.Opaque)], true);
        var phase = StableRandom.For("turbine", 0, $"{at.X:F0},{at.Z:F0}").Range(0, Mathf.Tau);
        moving.Add(time => rotor.Rotation = new Vector3((float)(-(phase + (time * RotorSpeed)) % Mathf.Tau), 0, 0));
    }

    /// <summary>Builds a round lighthouse in red and white, with the keeper's house at its foot.</summary>
    /// <param name="structures">Where it is added.</param>
    /// <param name="glass">Where its windows are added.</param>
    /// <param name="at">Its middle on the ground.</param>
    public static void Lighthouse(MeshBuilder structures, MeshBuilder glass, Vector3 at)
    {
        ArgumentNullException.ThrowIfNull(structures);
        const float height = 27;
        var rings = new List<Vector3[]>();
        const int bands = 5;
        for (var i = 0; i <= bands; i++)
        {
            var up = height * i / bands;
            rings.Add(Ring(20, Mathf.Lerp(3.6f, 2.2f, MathF.Pow(i / (float)bands, 0.85f)), i == 0 ? -4 : up, at));
        }

        using (structures.On(SurfaceKind.Render))
        {
            EarthWorks.Loft(structures, rings, (band, _) => band % 2 == 0 ? Red : White);
        }

        // The gallery, the lamp's glass and its roof.
        EarthWorks.Loft(structures, [Ring(20, 2.2f, height - 0.1f, at), Ring(20, 3.0f, height + 0.35f, at), Ring(20, 3.0f, height + 0.6f, at), Ring(20, 1.6f, height + 0.62f, at)], (_, _) => White);
        for (var i = 0; i < 20; i++)
        {
            var (a, b) = (Ring(20, 2.9f, height + 1.6f, at)[i], Ring(20, 2.9f, height + 1.6f, at)[(i + 1) % 20]);
            structures.Bar(a, b, 0.05f, Red);
            structures.Bar(a, a + (Vector3.Down * 1.0f), 0.035f, Red);
        }

        EarthWorks.Loft(structures, [Ring(12, 1.6f, height + 0.6f, at), Ring(12, 1.6f, height + 3.1f, at)], (_, face) => face % 3 == 0 ? White : new Color(0.55f, 0.66f, 0.66f));
        EarthWorks.Loft(structures, [Ring(12, 1.95f, height + 3.1f, at), Ring(12, 1.2f, height + 4.1f, at), Ring(12, 0.12f, height + 4.6f, at)], (_, _) => Red);
        structures.Bar(at + (Vector3.Up * (height + 4.5f)), at + (Vector3.Up * (height + 6.4f)), 0.05f, Red);

        // The keeper's house.
        var house = at + new Vector3(9.5f, 0, 2);
        var random = StableRandom.For("lighthouse");
        using (structures.On(SurfaceKind.Render))
        {
            structures.Box(house + (Vector3.Up * 0.4f), new Vector3(4.2f, 0, 0), Vector3.Up * 2.9f, new Vector3(0, 0, 3.0f), White);
        }

        using (structures.On(SurfaceKind.RoofTile))
        {
            Shapes.PitchedRoof(structures, new Vector3(house.X, 0, house.Z), Vector3.Right, 4.4f, Vector3.Back, 3.4f, house.Y + 3.2f, house.Y + 6.0f, new Color(0.62f, 0.27f, 0.18f), White);
        }

        foreach (var normal in new[] { Vector3.Back, Vector3.Forward })
        {
            var frame = FacadeFrame.Facing(house + (normal * 3.0f), normal, 8.4f);
            foreach (var u in new[] { 1.1f, 3.4f, 6.1f })
            {
                Openings.Window(structures, glass, frame, u, 0.9f, 1.1f, random.Range(1.3, 1.31), White, true);
            }
        }
    }

    private static Node3D Stand(Node3D parent, string name, Vector3 at, float turn)
    {
        var node = new Node3D { Name = name, Transform = new Transform3D(new Basis(Vector3.Up, -turn), at) };
        parent.AddChild(node, true);
        return node;
    }

    private static Vector3[] Ring(int sides, float radius, float height, Vector3 at = default) =>
        Enumerable.Range(0, sides).Select(i => at + new Vector3(MathF.Cos((i + 0.5f) * Mathf.Tau / sides) * radius, height, MathF.Sin((i + 0.5f) * Mathf.Tau / sides) * radius)).ToArray();

    // One sail in the plane across the axle: the stock, the lattice behind it and the cloth on half of it.
    private static void Sail(MeshBuilder mesh, float angle)
    {
        const float length = 12.2f;
        var out3 = new Vector3(0, MathF.Cos(angle), MathF.Sin(angle));
        var side = Vector3.Right.Cross(out3);
        Vector3 At(float along, float aside, float forward = 0) => (out3 * along) + (side * aside) + (Vector3.Right * forward);
        mesh.Bar(At(0, 0), At(length, 0), 0.17f, Red);
        for (var along = 2.4f; along <= length; along += 0.9f)
        {
            mesh.Bar(At(along, -0.35f, 0.05f), At(along, 1.95f, 0.05f), 0.035f, White);
        }

        foreach (var aside in new[] { 0.65f, 1.3f, 1.95f })
        {
            mesh.Bar(At(2.4f, aside, 0.05f), At(length, aside, 0.05f), 0.035f, White);
        }

        // The cloth, rolled out over the outer two thirds.
        var cloth = new Color(0.86f, 0.82f, 0.72f);
        foreach (var facing in new[] { Vector3.Right, Vector3.Left })
        {
            var lift = facing.X * 0.02f;
            mesh.Quad(At(3.6f, 0.3f, 0.1f + lift), At(length - 0.2f, 0.3f, 0.1f + lift), At(length - 0.2f, 1.85f, 0.1f + lift), At(3.6f, 1.85f, 0.1f + lift), cloth, facing);
        }
    }
}
