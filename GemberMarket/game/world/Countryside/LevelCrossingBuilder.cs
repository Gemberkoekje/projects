using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// A level crossing: on either side a stop line, and at the right of the road a post with a cross, two red lights and
/// half a barrier; the lights and the barriers are the moving scenery's.
/// </summary>
internal static class LevelCrossingBuilder
{
    // From the middle of the railway to the barriers and the stop lines, along the road.
    private const float ToBarrier = 7.4f;
    private const float ToStopLine = 9.6f;

    private static readonly Color White = new(0.92f, 0.91f, 0.87f);
    private static readonly Color Red = new(0.72f, 0.12f, 0.09f);
    private static readonly Color Grey = new(0.42f, 0.44f, 0.45f);

    /// <summary>Builds a crossing where a road crosses the railway near a point of it.</summary>
    /// <param name="parent">The node to add what moves to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="structures">Where what stands still is added.</param>
    /// <param name="roads">The roads.</param>
    /// <param name="rules">The street rules.</param>
    /// <param name="line">The railway.</param>
    /// <param name="rule">The crossing.</param>
    /// <param name="trains">The trains on that railway.</param>
    /// <param name="moving">The moving scenery.</param>
    /// <exception cref="InvalidDataException">No road crosses the railway there.</exception>
    public static void Build(Node3D parent, WorldMaterials materials, MeshBuilder structures, IReadOnlyList<SelectedSegment> roads, StreetRules rules, HeightLine line, LevelCrossingRule rule, IReadOnlyList<TrainRun> trains, MovingScenery moving)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(moving);
        var at = (float)rule.At;
        var middle = line.Line.PointAt(at);
        var road = roads.MinBy(r => r.Line.DistanceTo(middle));
        if (road is null || road.Line.DistanceTo(middle) > 6 || road.Record.OneWay)
        {
            throw new InvalidDataException($"No road of two directions crosses the railway at {rule.At} m.");
        }

        // Seconds until the lights start, below 0 while they flash; the train that comes first counts.
        double Until(double time) => trains.Select(t => t.Until(at, time)).Select(u => u > -rule.OpensAfter ? u - rule.ClosesBefore : double.MaxValue).DefaultIfEmpty(double.MaxValue).Min();
        var profile = RoadProfile.Of(road.Record, rules);
        var along = road.Line.Project(middle);
        foreach (var way in new[] { 1f, -1f })
        {
            var direction = road.Line.DirectionAt(along) * way;
            var right = new Vector2(-direction.Y, direction.X);
            Vector2 Point(float before, float aside) => middle - (direction * before) + (right * aside);
            StopLine(structures, Point(ToStopLine, 0.2f), Point(ToStopLine, profile.CarriageHalf - 0.2f), direction);

            var post = Point(ToBarrier, profile.OuterHalf + 0.95f);
            var place = RailwayBuilder.Facing(Polygons.To3(-direction), Polygons.To3(post));
            Post(structures, place);

            // The arm turns about the post's own X axis, so that it reaches over the lanes when it is down and points up when it is open. It passes in front of the lights.
            var arm = new Node3D { Name = "Barrier", Transform = place.TranslatedLocal(new Vector3(0.36f, 1.0f, 0)) };
            parent.AddChild(arm);
            var bar = new MeshBuilder();
            Arm(bar, profile.CarriageHalf + 0.75f);
            Neighbourhood.AddMesh(arm, "Arm", [(bar, materials.Opaque)], true);
            var lights = new[] { -0.3f, 0.3f }.Select(z => Light(parent, place * new Vector3(0.22f, 2.35f, z))).ToArray();
            moving.Add(new Barrier(Point(ToBarrier + 0.4f, profile.CarriageHalf / 2), direction, profile.CarriageHalf / 2, time => Until(time) < 0));
            moving.Add(time => Move(arm, lights, Until(time), rule));
        }
    }

    // The lights flash at once; the barriers go down a few seconds later, and up when the lights stop.
    private static void Move(Node3D arm, MeshInstance3D[] lights, double until, LevelCrossingRule rule)
    {
        const double wait = 4;
        const double takes = 6;
        var closed = until < 0 ? Math.Clamp((-until - wait) / takes, 0, 1) : 0;
        var passed = until + rule.ClosesBefore;
        if (passed < 0)
        {
            closed = Math.Min(closed, Math.Clamp((passed + rule.OpensAfter) / Math.Min(takes, rule.OpensAfter + 0.01), 0, 1));
        }

        var eased = closed * closed * (3 - (2 * closed));
        arm.GetChild<Node3D>(0).Rotation = new Vector3(Mathf.DegToRad((float)(-84 * (1 - eased))), 0, 0);
        for (var i = 0; i < lights.Length; i++)
        {
            lights[i].Visible = until < 0 && (int)Math.Floor(-until / 0.55) % 2 == i;
        }
    }

    private static void StopLine(MeshBuilder mesh, Vector2 from, Vector2 to, Vector2 direction)
    {
        var half = direction * 0.25f;
        mesh.Quad(Polygons.To3(from - half, Layers.Marking), Polygons.To3(to - half, Layers.Marking), Polygons.To3(to + half, Layers.Marking), Polygons.To3(from + half, Layers.Marking), White, Vector3.Up);
    }

    // X looks back at whoever comes; -Z... the road lies on the side of +Z.
    private static void Post(MeshBuilder mesh, Transform3D place)
    {
        void Box(Vector3 at, Vector3 half, Color colour) => mesh.Box(place * at, place.Basis.X * half.X, place.Basis.Y * half.Y, place.Basis.Z * half.Z, colour, 0.02f);
        Box(new Vector3(0, 0.6f, 0), new Vector3(0.24f, 0.6f, 0.2f), Grey);
        Box(new Vector3(0, 1.9f, 0), new Vector3(0.05f, 1.5f, 0.05f), White);
        Box(new Vector3(0.1f, 2.35f, 0), new Vector3(0.05f, 0.24f, 0.62f), new Color(0.12f, 0.12f, 0.13f));

        // The cross: two white boards with red ends.
        foreach (var tilt in new[] { -1f, 1f })
        {
            Vector3 On(float share) => place * new Vector3(0.09f, 3.15f + (0.36f * share), 0.62f * share * tilt);
            mesh.Bar(On(-0.72f), On(0.72f), 0.055f, White);
            mesh.Bar(On(-1), On(-0.72f), 0.056f, Red);
            mesh.Bar(On(0.72f), On(1), 0.056f, Red);
        }
    }

    // Lying along +Z from its hinge, in red and white, with a weight behind the hinge.
    private static void Arm(MeshBuilder mesh, float length)
    {
        mesh.Box(new Vector3(0, 0, -0.55f), new Vector3(0.10f, 0, 0), Vector3.Up * 0.14f, new Vector3(0, 0, 0.35f), Grey);
        const float band = 0.62f;
        var count = (int)MathF.Ceiling(length / band);
        for (var i = 0; i < count; i++)
        {
            var (from, to) = (i * band, Math.Min(length, (i + 1) * band));
            mesh.Box(new Vector3(0, 0, (from + to) / 2), new Vector3(0.03f, 0, 0), Vector3.Up * 0.065f, new Vector3(0, 0, (to - from) / 2), i % 2 == 0 ? White : Red);
        }
    }

    private static MeshInstance3D Light(Node3D parent, Vector3 at)
    {
        var light = new MeshInstance3D
        {
            Name = "Light",
            Position = at,
            Mesh = new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1, 0.12f, 0.06f), EmissionEnabled = true, Emission = new Color(1, 0.10f, 0.04f), EmissionEnergyMultiplier = 3.5f },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        parent.AddChild(light);
        return light;
    }
}
