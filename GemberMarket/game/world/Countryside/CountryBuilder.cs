using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// Builds what a stretch of country has between its roads and fields (game/world/country/): the floors of its woods, its
/// heath and pools, dikes, lanes and farms, railways with their trains, big bridges, ships, mills, wind turbines and a
/// lighthouse. The trees and plants come after it, from <see cref="CountryPlanter"/>.
/// </summary>
internal sealed class CountryBuilder
{
    // Heights above the land, clear of each other from far away.
    private const float Floor = 0.05f;
    private const float Heath = 0.075f;
    private const float Clearing = 0.085f;

    // Grass between a road and the wood beside it.
    private const float Verge = 4.5f;

    // The water in a pool lies this far below the land round it.
    private const float PoolDepth = 0.55f;

    private static readonly Color ForestFloor = new(0.27f, 0.29f, 0.14f);
    private static readonly Color Heather = new(0.42f, 0.32f, 0.33f);
    private static readonly Color Lane = new(0.55f, 0.53f, 0.49f);
    private static readonly Color DikePath = new(0.42f, 0.42f, 0.41f);
    private static readonly Color Basalt = new(0.31f, 0.32f, 0.33f);

    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly Landscape land;
    private readonly StreetBuilder streets;

    /// <summary>A builder for one stretch.</summary>
    /// <param name="map">The selection.</param>
    /// <param name="rules">The street rules.</param>
    /// <param name="land">The land.</param>
    /// <param name="streets">The street builder, for its bridges, its dunes and its grass.</param>
    public CountryBuilder(MapSelection map, StreetRules rules, Landscape land, StreetBuilder streets)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(land);
        ArgumentNullException.ThrowIfNull(streets);
        this.map = map;
        this.rules = rules;
        this.land = land;
        this.streets = streets;
    }

    /// <summary>What moves by itself, once built.</summary>
    public MovingScenery Moving { get; } = new();

    /// <summary>Where the trees round the farms stand, once built.</summary>
    public List<Vector2> FarmTrees { get; } = [];

    /// <summary>Builds everything.</summary>
    /// <param name="parent">The node to add to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="ground">Where what lies on the ground is added.</param>
    /// <param name="water">Where water is added.</param>
    /// <param name="structures">Where what stands on the ground is added.</param>
    /// <param name="glass">Where glass is added.</param>
    public void Build(Node3D parent, WorldMaterials materials, MeshBuilder ground, MeshBuilder water, MeshBuilder structures, MeshBuilder glass)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(water);
        ArgumentNullException.ThrowIfNull(structures);
        BuildFloors(ground);
        BuildPools(ground, water);
        BuildDikes(ground, structures);
        BuildLanes(ground);
        new CountryRoads(map, rules, land, streets.Bridges).Build(parent, materials, ground, structures);
        BuildRailways(parent, materials, ground, structures);
        foreach (var bridge in land.Rule.Bridges)
        {
            var middle = new Polyline(Landscape.ToPoints(bridge.Line));
            var road = map.Segments.Concat(map.Outlying).MinBy(s => s.Line.DistanceTo(middle.PointAt(middle.Length / 2)));
            BigBridgeBuilder.Build(structures, bridge, road is null ? (float)bridge.Half : RoadProfile.Of(road.Record, rules).OuterHalf);
        }

        foreach (var farm in land.Rule.Farms)
        {
            var at = Landscape.ToPoint(farm.At);
            var across = Vector2.FromAngle(Mathf.DegToRad((float)farm.Turn));
            var along = new Vector2(-across.Y, across.X);
            var random = StableRandom.For("farm", 0, $"{at.X:F0},{at.Y:F0}");
            var level = land.LevelAt(at);
            FarmTrees.AddRange(farm.Kind == FarmKind.Longhouse
                ? FarmBuilder.Longhouse(structures, glass, random, at, across, along, level)
                : FarmBuilder.Pyramid(structures, glass, random, at, across, along, level));
        }

        foreach (var (boat, i) in land.Rule.Boats.Select((b, i) => (b, i)))
        {
            ShipBuilder.Build(parent, materials, boat, (float)land.Rule.Water, i, Moving);
        }

        foreach (var mill in land.Rule.Mills)
        {
            LandmarkBuilder.Mill(parent, materials, Standing(mill), Mathf.DegToRad((float)mill.Turn), Moving);
        }

        foreach (var turbine in land.Rule.Turbines)
        {
            LandmarkBuilder.Turbine(parent, materials, Standing(turbine), Mathf.DegToRad((float)turbine.Turn), Moving);
        }

        foreach (var lighthouse in land.Rule.Lighthouses)
        {
            LandmarkBuilder.Lighthouse(structures, glass, Standing(lighthouse));
        }

        Moving.Show(0);
    }

    private Vector3 Standing(StandingRule rule)
    {
        var at = Landscape.ToPoint(rule.At);
        return Polygons.To3(at, land.LevelAt(at) + streets.Dunes.HeightAt(at));
    }

    private void BuildFloors(MeshBuilder ground)
    {
        var woods = land.Rule.Woods.Select(w => Polygons.CounterClockwise(Landscape.ToPoints(w.Outline))).ToList();
        var heaths = land.Rule.Heaths.Select(h => Polygons.CounterClockwise(Landscape.ToPoints(h))).ToList();
        var clearings = land.Rule.Clearings.Select(c => Polygons.CounterClockwise(Landscape.ToPoints(c))).ToList();
        if (woods.Count + heaths.Count == 0)
        {
            return;
        }

        var holes = new List<Vector2[]>(map.Water);
        foreach (var segment in map.Segments.Concat(map.Outlying))
        {
            var profile = RoadProfile.Of(segment.Record, rules);
            holes.AddRange(Geometry2D.OffsetPolyline([.. segment.Line.Points], Math.Max(land.RoadRoom(segment.Record, profile) - 2, profile.OuterHalf + Verge), Geometry2D.PolyJoinType.Miter, Geometry2D.PolyEndType.Round));
        }

        holes.AddRange(land.Tracks.SelectMany(t => Landscape.Outline(t.Line.Points, Landscape.TrackHalf + 1.6f)));
        holes.AddRange(land.RailwayOutlines);
        holes.AddRange(land.Ponds.Select(p => Polygons.Offset(p.Outline, 1)));
        holes.AddRange(map.Areas.Where(a => a.Area.Kind is AreaKind.CarPark or AreaKind.Yard).SelectMany(a => a.Pieces));
        for (var i = 0; i < woods.Count; i++)
        {
            foreach (var piece in Polygons.Subtract(woods[i], [.. holes, .. heaths, .. clearings]))
            {
                streets.Grass(ground, piece, land.LevelAt(Polygons.Centre(woods[i])) + Floor + (i * 0.0012f), ForestFloor, "wood");
            }
        }

        foreach (var piece in heaths.SelectMany(h => Polygons.Subtract(h, holes)))
        {
            streets.Grass(ground, piece, land.Level + Heath, Heather, "heath");
        }

        foreach (var piece in clearings.SelectMany(c => Polygons.Subtract(c, holes)))
        {
            streets.Grass(ground, piece, land.Level + Clearing, Palette.Parse(rules.Meadow), "clearing");
        }
    }

    private void BuildPools(MeshBuilder ground, MeshBuilder water)
    {
        foreach (var (outline, level) in land.Ponds)
        {
            StreetBuilder.Fill(water, outline, level - PoolDepth, Colors.White, "pool");
            using var grass = ground.On(SurfaceKind.Grass);
            for (var i = 0; i < outline.Length; i++)
            {
                var (a, b) = (outline[i], outline[(i + 1) % outline.Length]);
                var inward = -Polygons.OutwardNormal(a, b) * 1.7f;
                ground.Quad(Polygons.To3(a, level), Polygons.To3(b, level), Polygons.To3(b + inward, level - PoolDepth - 0.2f), Polygons.To3(a + inward, level - PoolDepth - 0.2f), Palette.Shade(Palette.Parse(rules.Meadow), 0.9f), Vector3.Up);
            }
        }
    }

    private void BuildDikes(MeshBuilder ground, MeshBuilder structures)
    {
        var bottom = Math.Min(land.Lowest, (float)land.Rule.Water) - 0.6f;
        foreach (var bank in land.Rule.Banks)
        {
            var line = new HeightLine(new Polyline(Landscape.ToPoints(bank.Line)), _ => (float)bank.Top);
            var half = (float)bank.Half;
            if (bank.Stone)
            {
                using var stone = structures.On(SurfaceKind.Stone);
                EarthWorks.Bank(structures, line, 0, line.Length, half, half, (float)bank.Slope, bottom, Basalt);
                EarthWorks.EndSlope(structures, line, line.Length, true, half, half, (float)bank.Slope, bottom, Basalt);
                continue;
            }

            using (ground.On(SurfaceKind.Grass))
            {
                EarthWorks.Bank(ground, line, 0, line.Length, half, half, (float)bank.Slope, bottom, Palette.Shade(Palette.Parse(rules.Meadow), 1.04f));
            }

            if (bank.Path)
            {
                using var asphalt = ground.On(SurfaceKind.Asphalt);
                EarthWorks.Strip(ground, line, 0, line.Length, -1.2f, 1.2f, 0.03f, DikePath);
            }
        }
    }

    private void BuildLanes(MeshBuilder ground)
    {
        foreach (var track in land.Tracks)
        {
            if (land.Level < 0)
            {
                using var grass = ground.On(SurfaceKind.Grass);
                var top = new HeightLine(track.Line, at => track.HeightAt(at) - 0.02f);
                EarthWorks.Bank(ground, top, 0, track.Length, Landscape.TrackHalf + 0.5f, Landscape.TrackHalf + 0.5f, 1.6f, land.Lowest - 0.4f, Palette.Parse(rules.Meadow));
            }

            using var surface = ground.On(land.Rule.Woods.Any(w => Polygons.Contains(Landscape.ToPoints(w.Outline), track.Line.PointAt(track.Length / 2))) ? SurfaceKind.Sand : SurfaceKind.Slab);
            EarthWorks.Strip(ground, track, 0, track.Length, -Landscape.TrackHalf, Landscape.TrackHalf, Layers.Pavement, Lane);
        }
    }

    private void BuildRailways(Node3D parent, WorldMaterials materials, MeshBuilder ground, MeshBuilder structures)
    {
        const float near = 240;
        var core = Polygons.Bounds(map.Core).Grow(near);
        bool IsNear(Vector2 at) => core.HasPoint(at) && (Polygons.Contains(map.Core, at) || Polygons.DistanceToOutline(map.Core, at) < near);
        for (var i = 0; i < land.Railways.Count; i++)
        {
            var (line, rule) = (land.Railways[i], land.Rule.Railways[i]);
            var over = rule.Over.Select(o => ((float)o[0], (float)o[1])).ToList();
            RailwayBuilder.Build(parent, materials, ground, structures, line, over, land, Palette.Parse(rules.Meadow), rule.Level.Select(l => (float)l.At).ToList(), IsNear);
            var trains = land.Rule.Trains.Where(t => t.Railway == i).Select(t => new TrainRun(line, t)).ToList();
            foreach (var train in trains)
            {
                TrainBuilder.Build(parent, materials, train, Moving);
            }

            foreach (var crossing in rule.Level)
            {
                LevelCrossingBuilder.Build(parent, materials, structures, map.Segments, rules, line, crossing, trains, Moving);
            }
        }
    }
}
