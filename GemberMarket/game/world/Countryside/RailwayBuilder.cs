using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// A railway of two tracks: ballast, sleepers and rails, on a bank where the land is lower, with masts and wires over it,
/// bridges over the roads that pass under it and the posts of its level crossings. Trains keep to the right.
/// </summary>
internal static class RailwayBuilder
{
    /// <summary>From the middle of the railway to the middle of a track.</summary>
    public const float ToTrack = 2.0f;

    /// <summary>How high the contact wire hangs over the rails.</summary>
    public const float WireHeight = 5.5f;

    // From the middle of a track to a rail.
    private const float ToRail = 0.75f;
    private const float BallastHalf = 4.1f;
    private const float MastEvery = 56;
    private const float MastAway = 4.75f;
    private const float SleeperEvery = 0.68f;

    // Sleepers and rail fastenings only show from close by.
    private const float SleepersNear = 260;

    private static readonly Color Ballast = new(0.45f, 0.41f, 0.37f);
    private static readonly Color Rail = new(0.42f, 0.35f, 0.31f);
    private static readonly Color Shine = new(0.72f, 0.72f, 0.72f);
    private static readonly Color Sleeper = new(0.60f, 0.58f, 0.54f);
    private static readonly Color Mast = new(0.55f, 0.60f, 0.58f);
    private static readonly Color Wire = new(0.22f, 0.24f, 0.24f);
    private static readonly Color Concrete = new(0.70f, 0.69f, 0.65f);

    /// <summary>Builds a railway.</summary>
    /// <param name="parent">The node to add the sleepers and masts to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="ground">Where what lies on the ground is added.</param>
    /// <param name="structures">Where what stands on it is added.</param>
    /// <param name="line">The middle between its tracks, at the height of the rails.</param>
    /// <param name="over">Where it is on a bridge over a road.</param>
    /// <param name="land">The land.</param>
    /// <param name="green">The grass on its banks.</param>
    /// <param name="crossings">Where along it roads cross it on the level.</param>
    /// <param name="isNear">Whether a point is so near to the road that its sleepers may be seen.</param>
    public static void Build(
        Node3D parent,
        WorldMaterials materials,
        MeshBuilder ground,
        MeshBuilder structures,
        HeightLine line,
        IReadOnlyList<(float From, float To)> over,
        Landscape land,
        Color green,
        IReadOnlyList<float> crossings,
        Func<Vector2, bool> isNear)
    {
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(land);
        ArgumentNullException.ThrowIfNull(crossings);
        ArgumentNullException.ThrowIfNull(isNear);
        BuildBanks(ground, structures, line, over, land.Lowest - 0.5f, green);
        BuildBallast(ground, line);
        foreach (var rail in new[] { -ToTrack - ToRail, -ToTrack + ToRail, ToTrack - ToRail, ToTrack + ToRail })
        {
            EarthWorks.Beam(structures, line, 0, line.Length, rail - 0.045f, rail + 0.045f, -0.16f, -0.004f, Rail, 18);
            EarthWorks.Strip(structures, line, 0, line.Length, rail - 0.034f, rail + 0.034f, 0, Shine);
        }

        foreach (var (from, to) in over)
        {
            BuildBridge(structures, line, from, to);
        }

        var sleepers = new List<Transform3D>();
        for (var at = 1f; at < line.Length; at += SleeperEvery)
        {
            if (isNear(line.Line.PointAt(at)))
            {
                foreach (var track in new[] { -ToTrack, ToTrack })
                {
                    sleepers.Add(Placed(line, at, track, -0.19f));
                }
            }
        }

        var sleeper = new MeshBuilder();
        sleeper.Box(Vector3.Zero, new Vector3(0.13f, 0, 0), Vector3.Up * 0.06f, new Vector3(0, 0, 1.25f), Sleeper);
        Scatter.Add(parent, "Sleepers", sleeper, materials.Opaque, sleepers, [], SleepersNear);
        BuildWires(parent, materials, structures, line, crossings.Concat(over.Select(o => (o.From + o.To) / 2)).ToList());
    }

    /// <summary>Where something stands or lies along a line, its X axis along it and its Z axis to the right.</summary>
    /// <param name="line">The line.</param>
    /// <param name="at">Where along it.</param>
    /// <param name="right">How far to the right.</param>
    /// <param name="up">How far above.</param>
    public static Transform3D Placed(HeightLine line, float at, float right, float up)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Facing(line.DirectionAt(at), line.At(at, right, up));
    }

    /// <summary>A place with its X axis in a direction and its Z axis level, to the right.</summary>
    public static Transform3D Facing(Vector3 direction, Vector3 at)
    {
        var right = direction.Cross(Vector3.Up).Normalized();
        return new Transform3D(new Basis(direction, right.Cross(direction), right), at);
    }

    private static void BuildBanks(MeshBuilder ground, MeshBuilder structures, HeightLine line, IReadOnlyList<(float From, float To)> over, float bottom, Color green)
    {
        // The top of the bank lies under the ballast.
        var top = new HeightLine(line.Line, at => line.HeightAt(at) - 0.55f);
        var start = 0f;
        foreach (var (from, to) in over.OrderBy(o => o.From).Append((From: line.Length, To: line.Length)))
        {
            using (ground.On(SurfaceKind.Grass))
            {
                EarthWorks.Bank(ground, top, start, from, Landscape.RailHalf, Landscape.RailHalf, Landscape.RailSlope, bottom, green);
            }

            if (from < line.Length)
            {
                using var stone = structures.On(SurfaceKind.Stone);
                EarthWorks.EndWall(structures, top, from, true, Landscape.RailHalf, Landscape.RailSlope, bottom, Concrete);
                EarthWorks.EndWall(structures, top, to, false, Landscape.RailHalf, Landscape.RailSlope, bottom, Concrete);
            }

            start = to;
        }
    }

    private static void BuildBallast(MeshBuilder ground, HeightLine line)
    {
        using var stones = ground.On(SurfaceKind.Gravel);
        var bed = new HeightLine(line.Line, at => line.HeightAt(at) - 0.17f);
        EarthWorks.Strip(ground, bed, 0, line.Length, -BallastHalf, BallastHalf, 0, Ballast);
        var rows = HeightLine.Stations(0, line.Length, 9);
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var (a, b) = (bed.At(rows[i], side * BallastHalf), bed.At(rows[i + 1], side * BallastHalf));
                var (c, d) = (bed.At(rows[i + 1], side * (BallastHalf + 0.75f), -0.45f), bed.At(rows[i], side * (BallastHalf + 0.75f), -0.45f));
                ground.Quad(a, b, c, d, Palette.Shade(Ballast, 0.94f), Vector3.Up);
            }
        }
    }

    // A trough of concrete on a pier between the carriageways.
    private static void BuildBridge(MeshBuilder structures, HeightLine line, float from, float to)
    {
        using var stone = structures.On(SurfaceKind.Stone);
        EarthWorks.Beam(structures, line, from - 0.6f, to + 0.6f, -5.3f, 5.3f, -1.75f, -0.34f, Concrete);
        foreach (var side in new[] { -5.45f, 5.45f })
        {
            EarthWorks.Beam(structures, line, from - 2.5f, to + 2.5f, side - 0.18f, side + 0.18f, -1.95f, 0.75f, Palette.Shade(Concrete, 1.05f));
        }

        var middle = (from + to) / 2;
        var place = Placed(line, middle, 0, 0);
        foreach (var away in new[] { -3.3f, 0, 3.3f })
        {
            structures.Box(place * new Vector3(0, -7.2f, away), place.Basis.X * 0.42f, Vector3.Up * 5.5f, place.Basis.Z * 0.75f, Concrete, 0.12f);
        }
    }

    private static void BuildWires(Node3D parent, WorldMaterials materials, MeshBuilder structures, HeightLine line, List<float> roads)
    {
        // Masts keep off the roads: one that would stand on a road moves along to beside it.
        const float clear = 24;
        var places = new List<float>();
        for (var at = MastEvery / 2; at < line.Length; at += MastEvery)
        {
            var road = roads.Where(r => Math.Abs(r - at) < clear).DefaultIfEmpty(float.NaN).First();
            places.Add(float.IsNaN(road) ? at : road + (at < road ? -clear : clear));
        }

        var masts = new List<Transform3D>();
        foreach (var at in places)
        {
            // Turned about, so that the arm always reaches from the mast to its own track.
            masts.Add(Placed(line, at, MastAway, -0.6f));
            var other = Placed(line, at, -MastAway, -0.6f);
            masts.Add(new Transform3D(new Basis(-other.Basis.X, other.Basis.Y, -other.Basis.Z), other.Origin));
        }

        Scatter.Add(parent, "Overhead line masts", MastMesh(), materials.Opaque, masts, [], 1500);
        foreach (var track in new[] { -ToTrack, ToTrack })
        {
            foreach (var (at, next) in places.Zip(places.Skip(1)))
            {
                const int parts = 6;
                for (var i = 0; i < parts; i++)
                {
                    float Sag(int k) => WireHeight + 1.25f - (3.1f * k / parts * (1 - (k / (float)parts)));
                    var (a, b) = (Mathf.Lerp(at, next, i / (float)parts), Mathf.Lerp(at, next, (i + 1) / (float)parts));
                    structures.Bar(line.At(a, track, WireHeight), line.At(b, track, WireHeight), 0.018f, Wire);
                    structures.Bar(line.At(a, track, Sag(i)), line.At(b, track, Sag(i + 1)), 0.018f, Wire);
                    structures.Bar(line.At(b, track, WireHeight), line.At(b, track, Sag(i + 1)), 0.010f, Wire);
                }
            }
        }
    }

    // A mast beside the track, its foot in the bank; -Z is towards the track.
    private static MeshBuilder MastMesh()
    {
        const float reach = MastAway - ToTrack;
        var mesh = new MeshBuilder();
        mesh.Box(new Vector3(0, 0.1f, 0), new Vector3(0.35f, 0, 0), Vector3.Up * 0.55f, new Vector3(0, 0, 0.35f), Concrete);
        mesh.Box(new Vector3(0, 4.2f, 0), new Vector3(0.11f, 0, 0), Vector3.Up * 4.1f, new Vector3(0, 0, 0.13f), Mast);
        mesh.Bar(new Vector3(0, WireHeight + 0.75f, 0), new Vector3(0, WireHeight + 1.85f, -reach), 0.04f, Mast);
        mesh.Bar(new Vector3(0, WireHeight + 1.95f, 0), new Vector3(0, WireHeight + 1.85f, -reach), 0.03f, Mast);
        mesh.Bar(new Vector3(0, WireHeight + 0.75f, 0), new Vector3(0, WireHeight + 0.68f, -reach - 0.2f), 0.03f, Mast);
        return mesh;
    }
}
