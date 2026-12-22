using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// What a road in the country has besides its asphalt: the bank it lies on, its lines, the reflector posts beside it,
/// and a motorway's hard shoulders and crash barriers.
/// </summary>
internal sealed class CountryRoads
{
    // From this maximum speed, in km/h, a road has lines along its edges.
    private const int Fast = 80;
    private const float LeftShoulder = 0.9f;
    private const float PostEvery = 45;
    private const float CentreLine = 0.1f;
    private const float BarrierPostEvery = 4;

    private static readonly Color Zinc = new(0.66f, 0.69f, 0.70f);

    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly Landscape land;
    private readonly List<BridgeSpan> brick;
    private readonly List<(Polyline Line, float Half)> bridges;
    private readonly List<Transform3D> posts = [];
    private readonly List<Transform3D> barrierPosts = [];

    /// <summary>The roads of a stretch of country.</summary>
    /// <param name="map">The selection.</param>
    /// <param name="rules">The street rules.</param>
    /// <param name="land">The land.</param>
    /// <param name="brick">The brick bridges.</param>
    public CountryRoads(MapSelection map, StreetRules rules, Landscape land, List<BridgeSpan> brick)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(land);
        ArgumentNullException.ThrowIfNull(brick);
        this.map = map;
        this.rules = rules;
        this.land = land;
        this.brick = brick;
        bridges = land.Rule.Bridges.Select(b => (new Polyline(Landscape.ToPoints(b.Line)), (float)b.Half)).ToList();
    }

    /// <summary>The street rules for a stretch of country: its own water, no pavements outside a neighbourhood, and its own lines.</summary>
    /// <param name="rules">The town's rules.</param>
    /// <param name="country">The country.</param>
    public static StreetRules Adapt(StreetRules rules, CountryRule country)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(country);
        return rules with
        {
            Water = rules.Water with { Level = country.Water },
            Roads = rules.Roads.ToDictionary(r => r.Key, r => r.Key == RoadType.CityStreet && country.Pavements ? r.Value : r.Value with { HalfWidth = 0, CentreLine = false }),
        };
    }

    /// <summary>Builds the banks and the shoulders, paints the lines and puts up the posts and barriers.</summary>
    /// <param name="parent">The node to add to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="ground">Where what lies on the ground is added.</param>
    /// <param name="structures">Where what stands on it is added.</param>
    public void Build(Node3D parent, WorldMaterials materials, MeshBuilder ground, MeshBuilder structures)
    {
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(structures);
        foreach (var segment in map.Segments.Concat(map.Outlying))
        {
            var profile = RoadProfile.Of(segment.Record, rules);
            if (land.Level < 0)
            {
                BuildBank(ground, segment, profile);
            }

            if (segment.Record.RoadType == RoadType.CityStreet && land.Rule.Pavements)
            {
                continue;
            }

            if (Landscape.IsMotorway(segment.Record))
            {
                BuildMotorway(ground, structures, segment, profile);
            }
            else
            {
                Paint(ground, segment, profile);
                PlacePosts(segment, profile.OuterHalf + 0.95f);
            }
        }

        Scatter.Add(parent, "Reflector posts", ReflectorPost(), materials.Opaque, posts, [], 420);
        Scatter.Add(parent, "Crash barrier posts", BarrierPost(), materials.Opaque, barrierPosts, [], 260);
    }

    private void BuildBank(MeshBuilder ground, SelectedSegment segment, RoadProfile profile)
    {
        var line = new HeightLine(segment.Line, _ => -0.02f);
        var (left, right) = Landscape.Crest(segment.Record, profile);
        var bottom = land.Lowest - 0.5f;
        var green = Palette.Shade(Palette.Parse(rules.Meadow), 0.97f);
        foreach (var (from, to) in Ashore(segment.Line))
        {
            using var grass = ground.On(SurfaceKind.Grass);
            EarthWorks.Bank(ground, line, from, to, left, right, Landscape.RoadSlope, bottom, green);
            if (from > 0.5f)
            {
                EarthWorks.EndSlope(ground, line, from, false, left, right, Landscape.RoadSlope, bottom, green);
            }

            if (to < segment.Line.Length - 0.5f)
            {
                EarthWorks.EndSlope(ground, line, to, true, left, right, Landscape.RoadSlope, bottom, green);
            }
        }
    }

    // The parts of a road that aren't on a bridge.
    private List<(float From, float To)> Ashore(Polyline line)
    {
        const float step = 1;
        var parts = new List<(float From, float To)>();
        var start = -1f;
        for (var at = 0f; at <= line.Length + step; at += step)
        {
            var point = line.PointAt(at);
            var ashore = at <= line.Length && !bridges.Any(b => b.Line.DistanceTo(point) < b.Half * 0.7f) && !brick.Any(b => b.Covers(point, 0));
            if (ashore && start < 0)
            {
                start = at;
            }
            else if (!ashore && start >= 0)
            {
                parts.Add((start, Math.Min(line.Length, at)));
                start = -1;
            }
        }

        return parts;
    }

    // The lines of a fast road: its edges, two in the middle, and dashes between the lanes on either side.
    private void Paint(MeshBuilder ground, SelectedSegment segment, RoadProfile profile)
    {
        var line = segment.Line;
        var (from, to) = (Clear(segment, segment.From), line.Length - Clear(segment, segment.To));
        if (segment.Record.OneWay || to - from < 5)
        {
            return;
        }

        if (segment.Record.SpeedLimit < Fast)
        {
            if (segment.Record.RoadType != RoadType.CityStreet)
            {
                Dashes(ground, line, 0, from, to, (float)rules.Marking.Dash, (float)rules.Marking.Gap);
            }

            return;
        }

        var lane = (float)rules.Roads[segment.Record.RoadType].LaneWidth;
        foreach (var side in new[] { -1f, 1f })
        {
            Solid(ground, line, side * (profile.CarriageHalf - 0.2f), from, to);
            Solid(ground, line, side * 0.11f, from, to, CentreLine);
            for (var k = 1; k < segment.Record.LanesPerDirection; k++)
            {
                Dashes(ground, line, side * lane * k, from, to, 3, 6);
            }
        }
    }

    private void BuildMotorway(MeshBuilder ground, MeshBuilder structures, SelectedSegment segment, RoadProfile profile)
    {
        var line = segment.Line;
        var half = profile.CarriageHalf;
        var level = new HeightLine(line, _ => 0);
        var asphalt = Palette.Shade(profile.Surface, 0.93f);
        using (ground.On(SurfaceKind.Asphalt))
        {
            EarthWorks.Strip(ground, level, 0, line.Length, half - 0.05f, half + Landscape.HardShoulder, Layers.Carriageway(2), asphalt);
            EarthWorks.Strip(ground, level, 0, line.Length, -half - LeftShoulder, -half + 0.05f, Layers.Carriageway(2), asphalt);
        }

        Solid(ground, line, -half + 0.1f, 0, line.Length);
        Solid(ground, line, half - 0.1f, 0, line.Length);
        var lanes = segment.Record.LanesPerDirection;
        for (var k = 1; k < lanes; k++)
        {
            Dashes(ground, line, -half + (2 * half * k / lanes), 0, line.Length, 3, 9);
        }

        foreach (var (from, to) in Ashore(line).Where(p => p.To - p.From > 10))
        {
            foreach (var (away, turn) in new[] { (-half - LeftShoulder - 0.7f, 1f), (half + Landscape.HardShoulder + 0.8f, -1f) })
            {
                EarthWorks.Beam(structures, level, from + 1, to - 1, away - 0.04f, away + 0.04f, 0.44f, 0.60f, Zinc);
                EarthWorks.Beam(structures, level, from + 1, to - 1, away - 0.02f, away + 0.02f, 0.58f, 0.66f, Palette.Shade(Zinc, 0.8f));
                EarthWorks.Beam(structures, level, from + 1, to - 1, away - 0.04f, away + 0.04f, 0.64f, 0.78f, Zinc);
                for (var at = from + 2; at < to - 1; at += BarrierPostEvery)
                {
                    var facing = level.DirectionAt(at) * turn;
                    barrierPosts.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-facing.Z, facing.X)), level.At(at, away - (turn * 0.12f))));
                }
            }
        }

        PlacePosts(segment, half + Landscape.HardShoulder + 1.3f, true);
    }

    private void PlacePosts(SelectedSegment segment, float away, bool rightOnly = false)
    {
        var line = new HeightLine(segment.Line, _ => 0);
        for (var at = PostEvery / 2; at < line.Length - (PostEvery / 2); at += PostEvery)
        {
            foreach (var side in rightOnly ? new[] { 1f } : [-1f, 1f])
            {
                var place = line.At(at, side * away);
                var flat = new Vector2(place.X, place.Z);
                if (map.InWater(flat) || brick.Any(b => b.Covers(flat, 1)) || bridges.Any(b => b.Line.DistanceTo(flat) < b.Half + 1.5f) || OnRoad(flat, segment) || NearRails(flat))
                {
                    continue;
                }

                var facing = line.DirectionAt(at) * side;
                posts.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-facing.Z, facing.X)), place));
            }
        }
    }

    private bool OnRoad(Vector2 at, SelectedSegment but) =>
        map.Segments.Concat(map.Outlying).Any(s => s != but && s.Line.DistanceTo(at) < RoadProfile.Of(s.Record, rules).OuterHalf + 1);

    private bool NearRails(Vector2 at) => land.Railways.Any(r => r.Line.DistanceTo(at) < 9 && Math.Abs(r.HeightAt(r.Line.Project(at))) < 2);

    // How far from a node the lines stop: clear of a road that leaves there.
    private float Clear(SelectedSegment segment, int node)
    {
        var others = map.Segments.Concat(map.Outlying).Where(s => s != segment && (s.From == node || s.To == node)).ToList();
        return others.Count < 2 ? 0 : others.Max(s => RoadProfile.Of(s.Record, rules).OuterHalf) + 1.2f;
    }

    private void Solid(MeshBuilder ground, Polyline line, float away, float from, float to) => Solid(ground, line, away, from, to, (float)rules.Marking.Width);

    private void Solid(MeshBuilder ground, Polyline line, float away, float from, float to, float width)
    {
        var half = width / 2;
        EarthWorks.Strip(ground, new HeightLine(line, _ => 0), from, to, away - half, away + half, Layers.Marking, Palette.Parse(rules.Marking.Colour));
    }

    private void Dashes(MeshBuilder ground, Polyline line, float away, float from, float to, float dash, float gap)
    {
        for (var at = from + (gap / 2); at + dash < to; at += dash + gap)
        {
            Solid(ground, line, away, at, at + dash);
        }
    }

    // A white post with a black band and a reflector, its front towards +X.
    private static MeshBuilder ReflectorPost()
    {
        var mesh = new MeshBuilder();
        var white = new Color(0.90f, 0.90f, 0.87f);
        mesh.Box(new Vector3(0, 0.42f, 0), new Vector3(0.03f, 0, 0), Vector3.Up * 0.5f, new Vector3(0, 0, 0.06f), white);
        mesh.Box(new Vector3(0, 0.78f, 0), new Vector3(0.034f, 0, 0), Vector3.Up * 0.09f, new Vector3(0, 0, 0.064f), new Color(0.13f, 0.13f, 0.14f));
        mesh.Box(new Vector3(-0.036f, 0.78f, 0), new Vector3(0.01f, 0, 0), Vector3.Up * 0.05f, new Vector3(0, 0, 0.03f), new Color(0.78f, 0.13f, 0.08f));
        return mesh;
    }

    private static MeshBuilder BarrierPost()
    {
        var mesh = new MeshBuilder();
        mesh.Box(new Vector3(0, 0.3f, 0), new Vector3(0.05f, 0, 0), Vector3.Up * 0.45f, new Vector3(0, 0, 0.04f), Palette.Shade(Zinc, 0.85f));
        return mesh;
    }
}
