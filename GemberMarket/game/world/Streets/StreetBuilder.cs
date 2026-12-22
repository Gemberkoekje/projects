using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Countryside;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Builds the ground and the streets of the selection from the map's segments and areas: meadow and area
/// ground with the water cut out, canals and the moat with brick walls and stone copings, pavements,
/// carriageways with widths from their lanes and bike lanes, kerbs, markings, bridges and town gates.
/// </summary>
internal sealed class StreetBuilder
{
    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly Landscape land;
    private readonly Color pavement;
    private readonly Rect2 fine;

    /// <summary>A builder for one selection.</summary>
    /// <param name="map">The selection.</param>
    /// <param name="rules">The street rules.</param>
    /// <param name="land">How high the land lies round the roads.</param>
    /// <param name="backs">The stores that take their goods in at the back: vans have to be able to get there.</param>
    public StreetBuilder(MapSelection map, StreetRules rules, Landscape land, IEnumerable<StoreBackPlan> backs)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(land);
        ArgumentNullException.ThrowIfNull(backs);
        this.map = map;
        this.rules = rules;
        this.land = land;
        pavement = Palette.Parse(rules.Pavement);
        fine = Polygons.Bounds(map.Core).Grow(MathF.Min((float)map.Size.Margin, 420) + 80);
        Fields = new FieldBuilder(map, rules, land);
        Gardens = new GardenBuilder(rules);
        Parks = new ParkBuilder(map, rules);
        Dunes = new DuneBuilder(map, rules);
        Shore = new ShoreBuilder(map, rules);
        CarParks = new CarParkBuilder(map, rules);
        foreach (var back in backs)
        {
            AddDriveway(back);
        }
    }

    /// <summary>Where vehicles cross the pavements into yards and car parks, once built.</summary>
    public List<Driveway> Driveways { get; } = [];

    /// <summary>The polder round the town: its trees and cows, once built.</summary>
    public FieldBuilder Fields { get; }

    /// <summary>The back gardens: their bushes, once built.</summary>
    public GardenBuilder Gardens { get; }

    /// <summary>The parks: where their lawns are open, once built.</summary>
    public ParkBuilder Parks { get; }

    /// <summary>The dunes: their plants, once built.</summary>
    public DuneBuilder Dunes { get; }

    /// <summary>The beach: who is on it, once built.</summary>
    public ShoreBuilder Shore { get; }

    /// <summary>The car parks: their bays and trees, once built.</summary>
    public CarParkBuilder CarParks { get; }

    /// <summary>What a stretch of country has besides, once built; null round a town.</summary>
    public CountryBuilder Country { get; private set; } = null!;

    /// <summary>The bridges found while building; furniture keeps off them.</summary>
    public List<BridgeSpan> Bridges { get; private set; } = [];

    /// <summary>The town gates' outlines; furniture keeps off them.</summary>
    public List<Vector2[]> Gates { get; private set; } = [];

    /// <summary>Builds everything into meshes under <paramref name="parent"/>, with the given yards and gardens laid out.</summary>
    public void Build(Node3D parent, WorldMaterials materials, IReadOnlyList<Yard> yards)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        var big = land.Rule.Bridges.Select(b => (Line: new Polyline(Landscape.ToPoints(b.Line)), Half: (float)b.Half)).ToList();
        Bridges = BridgeFinder.Find(map, rules).Where(b => !big.Any(o => o.Line.DistanceTo((b.Start + b.End) / 2) < o.Half)).ToList();

        var ground = new MeshBuilder();
        var structures = new MeshBuilder();
        var glass = new MeshBuilder();
        BuildGround(ground);
        BankWalk(ground);
        BuildRoads(ground);
        Fields.Build(ground, structures, glass);
        Gardens.Build(ground, structures, yards);
        Dunes.Build(ground);
        Shore.Build(ground, structures, glass);
        CarParks.Build(ground, structures);
        Driveways.AddRange(CarParks.Entrances);
        BuildDriveways(ground);

        var water = new MeshBuilder();
        Parks.Build(ground, water, structures);
        foreach (var polygon in map.Water)
        {
            Fill(water, polygon, (float)rules.Water.Level, Shore.IsSea(polygon) ? Colors.Black : Colors.White, "water");
        }

        if (land.IsCountry)
        {
            Country = new CountryBuilder(map, rules, land, this);
            Country.Build(parent, materials, ground, water, structures, glass);
        }

        BuildQuayWalls(structures);
        BuildKerbs(structures);
        foreach (var bridge in Bridges)
        {
            BridgeBuilder.Build(structures, bridge, rules, pavement);
        }

        if (map.Size.Gates)
        {
            Gates = GateBuilder.Build(structures, glass, map, rules, Bridges);
        }

        Neighbourhood.AddMeshInSquares(parent, "Ground", [(ground, materials.Opaque)], false);
        Neighbourhood.AddMesh(parent, "Water", [(water, materials.Water)], false);
        Neighbourhood.AddMeshInSquares(parent, "Structures", [(structures, materials.Opaque), (glass, materials.Glass)], true);
    }

    /// <summary>How many metres the bank of a river in the country goes out for every metre down.</summary>
    /// <param name="drop">From the land down to the water.</param>
    public static float CountryBank(float drop) => Math.Max(1.55f, 1.8f / drop);

    // From where the van stands the way it looks, to the first street.
    private void AddDriveway(StoreBackPlan back)
    {
        for (var away = 2f; away < 60; away += 0.5f)
        {
            var at = back.VanAt + (back.VanFacing * away);
            if (map.Segments.Any(s => s.Line.DistanceTo(at) < Math.Max(RoadProfile.Of(s.Record, rules).PavementHalf, RoadProfile.Of(s.Record, rules).OuterHalf) + 0.3f))
            {
                if (Driveway.TryFind(map, rules, at, back.Rule.Kind == DeliveryPointKind.LoadingArea ? 8 : 4.6f, false, out var driveway))
                {
                    // On to where the yard starts, which may lie behind a verge.
                    var yards = map.Areas.Where(a => a.Area.Kind == AreaKind.Yard).SelectMany(a => a.Pieces).ToList();
                    var edge = away;
                    while (edge > 0 && !yards.Any(y => Polygons.Contains(y, back.VanAt + (back.VanFacing * edge))))
                    {
                        edge -= 0.5f;
                    }

                    var toYard = driveway.Segment.Line.DistanceTo(back.VanAt + (back.VanFacing * edge)) + 1.2f;
                    Driveways.Add(driveway with { Reach = Math.Max(driveway.Reach, toYard) });
                }

                return;
            }
        }

        GD.PushWarning($"GemberMarket world: no street runs past the loading bay of '{back.LotId}'.");
    }

    private void BuildDriveways(MeshBuilder mesh)
    {
        foreach (var driveway in Driveways)
        {
            var colour = Palette.Parse(rules.Areas[driveway.ToCarPark ? AreaKind.CarPark : AreaKind.Yard]);
            using (mesh.On(driveway.ToCarPark ? SurfaceKind.Asphalt : SurfaceKind.Clinker))
            {
                Fill(mesh, driveway.Outline, Layers.Driveway, colour, "driveway");
            }
        }
    }

    private void BuildGround(MeshBuilder mesh)
    {
        var far = Polygons.Corners(Polygons.Bounds(map.Region).Grow(2000));
        var pools = land.Ponds.Select(p => p.Outline).ToList();
        foreach (var piece in Polygons.Subtract(far, [.. map.Water, .. land.Basins.Select(b => b.Outline), .. pools]))
        {
            Grass(mesh, piece, land.Level + Layers.Meadow, Palette.Parse(rules.Meadow), "meadow");
        }

        foreach (var (outline, level) in land.Basins)
        {
            foreach (var piece in Polygons.Subtract(outline, [.. map.Water, .. pools]))
            {
                Grass(mesh, piece, level, Palette.Shade(Palette.Parse(rules.Meadow), 0.94f), "basin");
            }
        }

        foreach (var area in map.Areas.OrderBy(a => Layers.Area(a.Area.Kind)))
        {
            // The strip that a stretch of country is built round looks like the land it lies in.
            if (!rules.Areas.TryGetValue(area.Area.Kind, out var colour) || (land.IsCountry && area.Area.Kind == AreaKind.Rural))
            {
                continue;
            }

            foreach (var piece in area.Pieces.SelectMany(p => Polygons.Subtract(p, map.Water)))
            {
                if (area.Area.Kind == AreaKind.Square)
                {
                    using (mesh.On(SurfaceKind.Clinker))
                    {
                        Fill(mesh, piece, Layers.Area(area.Area.Kind), Palette.Shade(Palette.Parse(colour), 0.82f), area.Area.Id);
                    }

                    Paving(mesh, piece, Palette.Parse(colour));
                }
                else if (area.Area.Kind is AreaKind.Beach or AreaKind.Dunes or AreaKind.CarPark or AreaKind.Yard)
                {
                    using (mesh.On(Ground(area.Area.Kind)))
                    {
                        Fill(mesh, piece, Layers.Area(area.Area.Kind), Palette.Parse(colour), area.Area.Id);
                    }
                }
                else if (area.Area.Kind == AreaKind.OldTown)
                {
                    // Courts and alleys between the houses are paved; what is green has its own garden or park.
                    using (mesh.On(SurfaceKind.Clinker))
                    {
                        Fill(mesh, piece, Layers.Area(area.Area.Kind), Palette.Parse(colour), area.Area.Id);
                    }
                }
                else
                {
                    Grass(mesh, piece, Layers.Area(area.Area.Kind), Palette.Parse(colour), area.Area.Id);
                }
            }
        }
    }

    private static SurfaceKind Ground(AreaKind kind) => kind switch
    {
        AreaKind.Beach => SurfaceKind.Sand,
        AreaKind.Dunes => SurfaceKind.Dune,
        AreaKind.CarPark => SurfaceKind.Asphalt,
        _ => SurfaceKind.Clinker,
    };

    // A walk under the trees where the old town's wall stood: wherever there is grass between the town and its water.
    private void BankWalk(MeshBuilder mesh)
    {
        const float step = 2;
        const float shortest = 12;
        var ring = Polygons.Offset(map.Core, 5.8f);
        if (!map.Size.Gates || map.Water.Count == 0 || ring.Length < 3)
        {
            return;
        }

        var line = new Polyline([.. ring, ring[0]]);
        var walk = new List<Vector2>();
        using (mesh.On(SurfaceKind.Gravel))
        {
            for (var at = 0f; at <= line.Length + step; at += step)
            {
                var point = line.PointAt(Math.Min(at, line.Length));
                if (at <= line.Length && !map.InWater(point) && !map.NearHouses(point, 4) && map.DistanceToWater(point, 40) is > 2.5f and < 40)
                {
                    walk.Add(point);
                    continue;
                }

                if (walk.Count * step > shortest)
                {
                    Ribbon(mesh, [.. walk], -1.3f, 1.3f, Layers.GardenPath, Palette.Parse(rules.Dressing.ParkPath));
                }

                walk.Clear();
            }
        }
    }

    // A paved square: a border of darker setts round a lighter field, laid in bands 5 m apart.
    private static void Paving(MeshBuilder mesh, Vector2[] piece, Color colour)
    {
        var y = Layers.Area(AreaKind.Square);
        var field = Polygons.Offset(Polygons.CounterClockwise(piece), -1.8f);
        if (field.Length < 3)
        {
            return;
        }

        using (mesh.On(SurfaceKind.Sett))
        {
            Fill(mesh, field, y + 0.002f, colour, "square");
        }

        var bounds = Polygons.Bounds(field);
        var line = Palette.Shade(colour, 1.12f);
        for (var x = Mathf.Ceil(bounds.Position.X / 5) * 5; x < bounds.End.X; x += 5)
        {
            foreach (var band in Polygons.Intersect(field, Polygons.Corners(new Rect2(x - 0.09f, bounds.Position.Y, 0.18f, bounds.Size.Y))))
            {
                Fill(mesh, band, y + 0.004f, line, "square");
            }
        }

        for (var z = Mathf.Ceil(bounds.Position.Y / 5) * 5; z < bounds.End.Y; z += 5)
        {
            foreach (var band in Polygons.Intersect(field, Polygons.Corners(new Rect2(bounds.Position.X, z - 0.09f, bounds.Size.X, 0.18f))))
            {
                Fill(mesh, band, y + 0.004f, line, "square");
            }
        }
    }

    // A flat piece of ground. Clipping can leave an outline that touches itself, which won't triangulate:
    // such a piece is halved until the halves do.
    internal static void Fill(MeshBuilder mesh, Vector2[] polygon, float y, Color colour, string what) =>
        Fill(polygon, what, 0, p => mesh.Flat(p, y, colour));

    // Grass: the colour drifts a little over the map, drier here and lusher there, like a model's flock.
    internal void Grass(MeshBuilder mesh, Vector2[] polygon, float y, Color colour, string what)
    {
        var dry = new Color(0.68f, 0.66f, 0.42f);
        Color At(Vector2 p) => Palette.Shade(colour.Lerp(dry, 0.45f * ValueNoise.At(p, 70, 11)), 0.9f + (0.18f * ValueNoise.At(p, 16, 12)));
        using (mesh.On(SurfaceKind.Grass))
        {
            Fill(polygon, what, 0, p => mesh.Flat(p, y, At, 9, fine));
        }
    }

    private static void Fill(Vector2[] polygon, string what, int depth, Func<Vector2[], bool> flat)
    {
        // Slivers that nobody would miss may not triangulate either.
        if (flat(polygon) || Math.Abs(Polygons.SignedArea(polygon)) < 0.3f)
        {
            return;
        }

        if (depth >= 8)
        {
            GD.PushWarning($"GemberMarket world: couldn't triangulate a piece of '{what}' ({polygon.Length} points).");
            return;
        }

        foreach (var half in Polygons.Halves(polygon))
        {
            Fill(half, what, depth + 1, flat);
        }
    }

    private void BuildRoads(MeshBuilder mesh)
    {
        var marking = Palette.Parse(rules.Marking.Colour);
        var bike = Palette.Parse(rules.BikeLane.Colour);
        var all = map.Segments.Concat(map.Outlying).ToList();
        foreach (var segment in all)
        {
            var profile = RoadProfile.Of(segment.Record, rules);
            var points = segment.Line.Points.ToArray();
            if (profile.PavementHalf > profile.OuterHalf + 0.05f)
            {
                // Clipper's own offset, so the inside of a sharp bend can't fold over itself; round ends fill the
                // wedge on the outside of a bend where two segments meet.
                var outlines = Geometry2D.OffsetPolyline(points, profile.PavementHalf, Geometry2D.PolyJoinType.Miter, Geometry2D.PolyEndType.Round);
                foreach (var piece in outlines.Where(o => Polygons.SignedArea(o) > 0 == Polygons.SignedArea(outlines[0]) > 0).SelectMany(o => Polygons.Subtract(o, map.Water)))
                {
                    using (mesh.On(SurfaceKind.Slab))
                    {
                        Fill(mesh, piece, Layers.Pavement, pavement, segment.Record.Id);
                    }
                }
            }

            var y = Layers.Carriageway(profile.Priority);
            using (mesh.On(Paved(segment)))
            {
                Ribbon(mesh, points, -profile.CarriageHalf, profile.CarriageHalf, y, profile.Surface);
                var start = Trim(segment, segment.From);
                var end = segment.Line.Length - Trim(segment, segment.To);
                if (segment.Record.RoadType == RoadType.OldTown && end - start > 1)
                {
                    // A gutter of darker clinkers along each kerb, stopping where the kerb does.
                    var gutter = Palette.Shade(profile.Surface, 0.74f);
                    var kerbside = segment.Line.Slice(start, end);
                    Ribbon(mesh, kerbside, profile.CarriageHalf - 0.42f, profile.CarriageHalf, y + 0.001f, gutter);
                    Ribbon(mesh, kerbside, -profile.CarriageHalf, -profile.CarriageHalf + 0.42f, y + 0.001f, gutter);
                }
            }

            if (segment.Record.BikeLane)
            {
                using (mesh.On(SurfaceKind.Asphalt))
                {
                    Ribbon(mesh, points, profile.CarriageHalf, profile.OuterHalf, y, bike);
                    Ribbon(mesh, points, -profile.OuterHalf, -profile.CarriageHalf, y, bike);
                }
            }

            var from = Trim(segment, segment.From);
            var to = segment.Line.Length - Trim(segment, segment.To);
            if (profile.CentreLine)
            {
                Dashes(mesh, segment.Line, 0, from, to, (float)rules.Marking.Dash, (float)rules.Marking.Gap, marking);
            }

            if (segment.Record.BikeLane)
            {
                Dashes(mesh, segment.Line, profile.CarriageHalf, from, to, 1.0f, 1.0f, marking);
                Dashes(mesh, segment.Line, -profile.CarriageHalf, from, to, 1.0f, 1.0f, marking);
            }
        }

        // Junctions: a disc in the busiest road's surface covers the wedges between the roads' square ends. Where
        // just two roads meet (a bend, or a change of road type), each gets the half disc on its own side instead,
        // so neither surface spills into the other.
        for (var node = 0; node < map.Map.NodeCount; node++)
        {
            var centre = Polygons.From(map.Map.NodePosition(node));
            var meeting = all.Where(s => s.From == node || s.To == node).ToList();
            if (meeting.Count < 2)
            {
                continue;
            }

            if (meeting.Count == 2)
            {
                foreach (var segment in meeting)
                {
                    var profile = RoadProfile.Of(segment.Record, rules);
                    var turn = Away(segment, node).Angle();
                    var half = Enumerable.Range(0, 13).Select(i => centre + (Vector2.FromAngle(turn - (Mathf.Pi / 2) + (i * Mathf.Pi / 12)) * profile.CarriageHalf)).ToArray();
                    using (mesh.On(Paved(segment)))
                    {
                        mesh.Flat(half, Layers.Carriageway(profile.Priority) + 0.002f, profile.Surface);
                    }
                }

                continue;
            }

            var profiles = meeting.Select(s => RoadProfile.Of(s.Record, rules)).ToList();
            var top = profiles.OrderByDescending(p => p.Priority).First();
            var radius = profiles.Max(p => p.OuterHalf) + 0.1f;
            var disc = Enumerable.Range(0, 24).Select(i => centre + (Vector2.FromAngle(i * Mathf.Tau / 24) * radius)).ToArray();
            using (mesh.On(top.Priority == 0 ? SurfaceKind.Clinker : SurfaceKind.Asphalt))
            {
                mesh.Flat(disc, Layers.Carriageway(top.Priority) + 0.002f, top.Surface);
            }
        }
    }

    // Old-town streets are paved with clinkers, the rest with asphalt.
    private static SurfaceKind Paved(SelectedSegment segment) =>
        segment.Record.RoadType == RoadType.OldTown ? SurfaceKind.Clinker : SurfaceKind.Asphalt;

    // How far from a node a segment's kerbs and markings stop: clear of the other roads meeting there. Where the same
    // road just runs on through a node, such as a stop, they run on too.
    private float Trim(SelectedSegment segment, int node)
    {
        var others = map.Segments.Concat(map.Outlying).Where(s => s != segment && (s.From == node || s.To == node)).ToList();
        if (others.Count == 1
            && RoadProfile.Of(others[0].Record, rules) == RoadProfile.Of(segment.Record, rules)
            && Away(segment, node).Dot(Away(others[0], node)) < -0.95f)
        {
            return 0;
        }

        return others
            .Select(s => RoadProfile.Of(s.Record, rules).OuterHalf + 0.9f)
            .DefaultIfEmpty(0)
            .Max();
    }

    // The direction in which a segment leaves a node.
    private static Vector2 Away(SelectedSegment segment, int node) =>
        segment.From == node ? segment.Line.DirectionAt(0) : -segment.Line.DirectionAt(segment.Line.Length);

    private void BuildKerbs(MeshBuilder mesh)
    {
        var colour = Palette.Parse(rules.Kerb.Colour);
        var width = (float)rules.Kerb.Width;
        var height = (float)rules.Kerb.Height;
        using var stone = mesh.On(SurfaceKind.Stone);
        foreach (var segment in map.Segments)
        {
            var profile = RoadProfile.Of(segment.Record, rules);
            if (land.IsCountry && profile.PavementHalf <= profile.OuterHalf)
            {
                continue;
            }

            foreach (var (side, start, end) in new[] { -1f, 1f }.SelectMany(side => KerbPieces(segment, side, KerbFrom(segment, segment.From, side), segment.Line.Length - KerbFrom(segment, segment.To, side)).Select(p => (side, p.From, p.To))))
            {
                var line = segment.Line.Slice(start, end);
                var inner = Polyline.Offset(line, side * profile.OuterHalf);
                var outer = Polyline.Offset(line, side * (profile.OuterHalf + width));
                for (var i = 0; i + 1 < line.Length; i++)
                {
                    var a = Polygons.To3(inner[i]);
                    var b = Polygons.To3(inner[i + 1]);
                    var c = Polygons.To3(outer[i + 1]);
                    var d = Polygons.To3(outer[i]);
                    var up = Vector3.Up * height;
                    var outward = (c - b).Normalized();
                    mesh.Quad(a + up, b + up, c + up, d + up, colour, Vector3.Up);
                    mesh.Quad(a, b, b + up, a + up, colour, -outward);
                    mesh.Quad(d, c, c + up, d + up, colour, outward);
                }
            }
        }
    }

    // How far from a node the kerb on one side of a segment starts: at the corner where it meets the kerb of the next
    // road, which lies further away the sharper the two meet, and is nowhere on the side where no other road leaves.
    private float KerbFrom(SelectedSegment segment, int node, float side)
    {
        const float step = 0.2f;
        const float longest = 45;
        var others = map.Segments.Concat(map.Outlying)
            .Where(s => s != segment && (s.From == node || s.To == node))
            .Select(s => (Line: s.Line, Half: RoadProfile.Of(s.Record, rules).OuterHalf - 0.05f))
            .ToList();
        var half = RoadProfile.Of(segment.Record, rules).OuterHalf;
        var along = 0f;
        while (others.Count > 0 && along < Math.Min(longest, segment.Line.Length))
        {
            var at = segment.From == node ? along : segment.Line.Length - along;
            var direction = segment.Line.DirectionAt(at);
            var kerb = segment.Line.PointAt(at) + (new Vector2(-direction.Y, direction.X) * side * half);
            if (others.All(o => o.Line.DistanceTo(kerb) >= o.Half))
            {
                break;
            }

            along += step;
        }

        return along;
    }

    // A kerb runs the length of its street, but for the driveways.
    private IEnumerable<(float From, float To)> KerbPieces(SelectedSegment segment, float side, float from, float to)
    {
        var start = from;
        foreach (var driveway in Driveways.Where(d => d.Segment == segment && d.Side * side > 0).OrderBy(d => d.Along))
        {
            if (driveway.Along - driveway.Half > start + 0.2f)
            {
                yield return (start, Math.Min(to, driveway.Along - driveway.Half));
            }

            start = Math.Max(start, driveway.Along + driveway.Half);
        }

        if (to > start + 0.2f)
        {
            yield return (start, to);
        }
    }

    private void BuildQuayWalls(MeshBuilder mesh)
    {
        var wall = Palette.Parse(rules.Water.Wall);
        var algae = Palette.Shade(wall.Lerp(new Color(0.25f, 0.3f, 0.2f), 0.6f), 0.8f);
        var coping = Palette.Parse(rules.Water.Coping);
        var level = (float)rules.Water.Level;
        var copingWidth = (float)rules.Water.CopingWidth;
        var copingHeight = (float)rules.Water.CopingHeight;
        foreach (var (p, q) in map.QuayEdges)
        {
            var along = (q - p).Normalized();
            var inward2 = new Vector2(-along.Y, along.X);
            var inward = new Vector3(inward2.X, 0, inward2.Y);
            var a = Polygons.To3(p);
            var b = Polygons.To3(q);
            if (!map.HasQuay((p + q) / 2))
            {
                // A grassy bank, sloping under the water.
                var top = land.IsCountry ? land.LevelAt(((p + q) / 2) - (inward2 * 1.5f)) : 0;
                var steep = land.IsCountry ? CountryBank(top - level) : 2.1f / -level;
                var foot = (inward * steep * (top - level)) + (Vector3.Up * (level - top - 0.35f));
                var stretch = new Vector3(along.X, 0, along.Y) * 0.35f;
                (a, b) = (a + (Vector3.Up * top), b + (Vector3.Up * top));
                using (mesh.On(SurfaceKind.Grass))
                {
                    mesh.Quad(a, b, b + foot + stretch, a + foot - stretch, Palette.Shade(Palette.Parse(rules.Meadow), 0.86f), Vector3.Up);
                }

                continue;
            }

            using (mesh.On(SurfaceKind.Brick))
            {
                mesh.Quad(a + (Vector3.Up * 0.02f), b + (Vector3.Up * 0.02f), b + (Vector3.Up * (level - 0.6f)), a + (Vector3.Up * (level - 0.6f)), wall, inward);
            }

            var lip = inward * 0.01f;
            mesh.Quad(a + lip + (Vector3.Up * (level + 0.22f)), b + lip + (Vector3.Up * (level + 0.22f)), b + lip + (Vector3.Up * (level - 0.3f)), a + lip + (Vector3.Up * (level - 0.3f)), algae, inward);

            var middle = (p + q) / 2;
            if (Bridges.Any(s => s.Covers(middle, 0.6f)))
            {
                continue;
            }

            // The coping's top is copingHeight above the quay; it overhangs the water by 12 cm.
            var centre = Polygons.To3(middle - (inward2 * ((copingWidth / 2) - 0.12f)), (copingHeight - 0.1f) / 2);
            var halfLength = (p.DistanceTo(q) / 2) + 0.1f;
            using var stone = mesh.On(SurfaceKind.Stone);
            mesh.Box(centre, new Vector3(along.X, 0, along.Y) * halfLength, Vector3.Up * ((copingHeight + 0.1f) / 2), inward * (copingWidth / 2), coping, 0.03f);
        }
    }

    internal static void Ribbon(MeshBuilder mesh, Vector2[] line, float left, float right, float y, Color colour)
    {
        var a = Polyline.Offset(line, left);
        var b = Polyline.Offset(line, right);
        for (var i = 0; i + 1 < line.Length; i++)
        {
            mesh.Quad(Polygons.To3(a[i], y), Polygons.To3(a[i + 1], y), Polygons.To3(b[i + 1], y), Polygons.To3(b[i], y), colour, Vector3.Up);
        }
    }

    private void Dashes(MeshBuilder mesh, Polyline line, float offset, float from, float to, float dash, float gap, Color colour)
    {
        var half = (float)rules.Marking.Width / 2;
        for (var s = from + (gap / 2); s + (dash / 2) < to; s += dash + gap)
        {
            var piece = line.Slice(s, Math.Min(s + dash, to));
            Ribbon(mesh, piece, offset - half, offset + half, Layers.Marking, colour);
        }
    }
}
