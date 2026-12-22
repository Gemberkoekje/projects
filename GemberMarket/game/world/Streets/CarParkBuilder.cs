using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Lays out the map's car parks: rows of bays either side of an aisle, along the car park's longest side, wherever a
/// whole bay fits with room to drive in front of it, placed so that the most bays fit; in the bigger ones now and then a
/// planted island in place of two bays; and a way in from the nearest street, at the end of an aisle if there is one. It
/// says where the parked cars stand.
/// </summary>
internal sealed class CarParkBuilder
{
    private const float BayWidth = 2.5f;
    private const float BayDepth = 5.0f;
    private const float Aisle = 6.2f;
    private const float Edge = 1.2f;
    private const float Line = 0.05f;
    private const float Module = (2 * BayDepth) + Aisle;

    // Car parks with fewer bays than this get no islands: they need the room.
    private const int BigEnough = 60;

    // One island after so many bays, two bays wide.
    private const int IslandEvery = 17;

    private readonly MapSelection map;
    private readonly StreetRules rules;

    /// <summary>A builder for one selection.</summary>
    public CarParkBuilder(MapSelection map, StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        this.map = map;
        this.rules = rules;
    }

    /// <summary>The bays, once built: each one's middle and the way its car looks.</summary>
    public List<(Vector2 At, Vector2 Forward)> Bays { get; } = [];

    /// <summary>The ways in, once built.</summary>
    public List<Driveway> Entrances { get; } = [];

    /// <summary>The trees on the islands, once built.</summary>
    public List<Vector2> Trees { get; } = [];

    /// <summary>Paints the bays and builds the islands.</summary>
    public void Build(MeshBuilder ground, MeshBuilder structures)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(structures);
        var paint = Palette.Shade(Palette.Parse(rules.Marking.Colour), 0.94f);
        var roads = map.Segments.Select(s => (s.Line, Half: Math.Max(RoadProfile.Of(s.Record, rules).PavementHalf, RoadProfile.Of(s.Record, rules).OuterHalf), Bounds: Polygons.Bounds(s.Line.Points))).ToList();
        foreach (var area in map.Areas.Where(a => a.Area.Kind == AreaKind.CarPark))
        {
            foreach (var piece in area.Pieces)
            {
                Lay(ground, structures, area.Area.Id, Polygons.CounterClockwise(piece), paint, p => !roads.Any(r => r.Bounds.Grow(r.Half + 1).HasPoint(p) && r.Line.DistanceTo(p) < r.Half + 0.4f));
            }
        }
    }

    private void Lay(MeshBuilder ground, MeshBuilder structures, string id, Vector2[] ring, Color paint, Func<Vector2, bool> offTheRoad)
    {
        var inside = Polygons.Offset(ring, -Edge);
        if (inside.Length < 3)
        {
            return;
        }

        var longest = LongestSide(ring);
        var reach = ring.Max(p => p.DistanceTo(Polygons.Centre(ring)));
        var (along, origin, count) = BestGrid(ring, inside, longest, reach);
        var entrance = Entrance(ring, along, origin);
        var across = new Vector2(-along.Y, along.X);
        var y = Layers.Area(AreaKind.CarPark) + 0.012f;
        Vector2 At(float u, float v) => origin + (along * u) + (across * v);
        bool Fits(float u, float nose, int side) =>
            BayFits(ring, inside, origin, along, u, nose, side)
            && !InTheWay(entrance, At(u + (BayWidth / 2), nose + (side * BayDepth / 2)))
            && new[] { At(u, nose), At(u + BayWidth, nose), At(u, nose + (side * BayDepth)), At(u + BayWidth, nose + (side * BayDepth)) }.All(offTheRoad);

        for (var row = (int)(-reach / Module) - 2; row * Module < reach + Module; row++)
        {
            foreach (var side in new[] { -1, 1 })
            {
                // Bays back to back: their noses meet on the line between two aisles.
                var nose = row * Module;
                var tail = nose + (side * BayDepth);
                var (low, high) = (Math.Min(nose, tail), Math.Max(nose, tail));
                var before = false;
                for (var column = (int)(-reach / BayWidth) - 2; column * BayWidth < reach + BayWidth; column++)
                {
                    var u = column * BayWidth;
                    var fits = Fits(u, nose, side);
                    var inIsland = Math.Abs(column + (row * 5)) % IslandEvery;
                    var island = count >= BigEnough && fits && inIsland < 2 && Fits(u + ((1 - (2 * inIsland)) * BayWidth), nose, side);
                    if (fits || before)
                    {
                        Stripe(ground, At(u, low), At(u, high), y, paint);
                    }

                    if (island && inIsland == 0)
                    {
                        Island(structures, id, At(u + BayWidth, (low + high) / 2), along, across);
                    }
                    else if (fits && !island)
                    {
                        Stripe(ground, At(u, nose), At(u + BayWidth, nose), y, paint);
                        Bays.Add((At(u + (BayWidth / 2), (low + high) / 2), across * -side));
                    }

                    before = fits;
                }
            }
        }
    }

    // Which way the rows run, along the longest side or square to it, and where they start, so that the most bays fit.
    private static (Vector2 Along, Vector2 Origin, int Count) BestGrid(Vector2[] ring, Vector2[] inside, Vector2 longest, float reach)
    {
        const float step = 0.9f;
        var centre = Polygons.Centre(ring);
        var best = (Along: longest, Origin: centre, Count: -1);
        foreach (var along in new[] { longest, new Vector2(-longest.Y, longest.X) })
        {
            var across = new Vector2(-along.Y, along.X);
            for (var shift = 0f; shift < Module; shift += step)
            {
                var origin = centre + (across * shift);
                var count = 0;
                for (var row = (int)(-reach / Module) - 2; row * Module < reach + Module; row++)
                {
                    for (var column = (int)(-reach / BayWidth) - 2; column * BayWidth < reach + BayWidth; column++)
                    {
                        count += BayFits(ring, inside, origin, along, column * BayWidth, row * Module, 1) ? 1 : 0;
                        count += BayFits(ring, inside, origin, along, column * BayWidth, row * Module, -1) ? 1 : 0;
                    }
                }

                // Rows along the longest side look best, so the other way has to win clearly.
                if (count > best.Count * (along == longest ? 1f : 1.15f))
                {
                    best = (along, origin, count);
                }
            }
        }

        return best;
    }

    // Whether a bay fits, with room behind the car to drive.
    private static bool BayFits(Vector2[] ring, Vector2[] inside, Vector2 origin, Vector2 along, float u, float nose, int side)
    {
        var across = new Vector2(-along.Y, along.X) * side;
        var corner = origin + (along * u) + (new Vector2(-along.Y, along.X) * nose);
        var far = along * BayWidth;
        var tail = across * BayDepth;
        return Polygons.Contains(inside, corner)
            && Polygons.Contains(inside, corner + far)
            && Polygons.Contains(inside, corner + tail)
            && Polygons.Contains(inside, corner + far + tail)
            && Polygons.Contains(ring, corner + (far / 2) + (across * (BayDepth + Aisle - 0.8f)));
    }

    // Where the car park comes nearest to a street, preferably where an aisle ends: the way in, and how it runs inwards.
    private (Vector2 At, Vector2 Inwards) Entrance(Vector2[] ring, Vector2 along, Vector2 origin)
    {
        var across = new Vector2(-along.Y, along.X);
        var outline = new Polyline([.. ring, ring[0]]);
        var best = float.MaxValue;
        var found = (At: Vector2.Zero, Inwards: Vector2.Zero);
        var way = default(Driveway);
        for (var s = 0f; s < outline.Length; s += 0.5f)
        {
            var at = outline.PointAt(s);
            if (!Driveway.TryFind(map, rules, at, 3, true, out var driveway))
            {
                continue;
            }

            // The aisles lie halfway between two lines of noses.
            var v = ((at - origin).Dot(across) / Module) - 0.5f;
            var offAisle = Math.Abs(v - Mathf.Round(v)) * Module;
            var inwards = -Polygons.OutwardNormal(outline.PointAt(Math.Max(0, s - 0.2f)), outline.PointAt(Math.Min(outline.Length, s + 0.2f)));
            var askew = 1 - Math.Abs(inwards.Dot(along));
            var toCorner = ring.Min(p => p.DistanceTo(at));
            var score = driveway.Reach - Math.Max(driveway.Profile.PavementHalf, driveway.Profile.OuterHalf) + (offAisle * 1.2f) + (askew * 9) + Math.Max(0, 4 - toCorner);
            if (score < best)
            {
                (best, found, way) = (score, (at, inwards), driveway);
            }
        }

        if (way is not null)
        {
            Entrances.Add(way);
        }

        return found;
    }

    // Whether a bay's middle is where cars come in: a lane from the entrance to the nearest aisle.
    private static bool InTheWay((Vector2 At, Vector2 Inwards) entrance, Vector2 bay)
    {
        if (entrance.Inwards == Vector2.Zero)
        {
            return false;
        }

        var from = bay - entrance.At;
        return from.Dot(entrance.Inwards) is > -3 and < 8.5f && Math.Abs(from.Cross(entrance.Inwards)) < 4.4f;
    }

    private static void Stripe(MeshBuilder mesh, Vector2 from, Vector2 to, float y, Color paint)
    {
        var side = (to - from).Normalized();
        side = new Vector2(-side.Y, side.X) * Line;
        mesh.Quad(Polygons.To3(from - side, y), Polygons.To3(to - side, y), Polygons.To3(to + side, y), Polygons.To3(from + side, y), paint, Vector3.Up);
    }

    private void Island(MeshBuilder mesh, string id, Vector2 middle, Vector2 along, Vector2 across)
    {
        var u = Polygons.To3(along);
        var v = Polygons.To3(across);
        using (mesh.On(SurfaceKind.Stone))
        {
            mesh.Box(Polygons.To3(middle, 0.05f), u * (BayWidth - 0.35f), Vector3.Up * 0.09f, v * ((BayDepth / 2) - 0.2f), Palette.Parse(rules.Kerb.Colour), 0.03f);
        }

        var random = StableRandom.For(id, (int)((middle.X * 7) + middle.Y), "island");
        using (mesh.On(SurfaceKind.Hedge))
        {
            mesh.Box(Polygons.To3(middle, 0.28f), u * (BayWidth - 0.6f), Vector3.Up * 0.2f, v * ((BayDepth / 2) - 0.45f), Palette.Parse(random.Pick(rules.Dressing.Hedges)), 0.12f);
        }

        Trees.Add(middle);
    }

    private static Vector2 LongestSide(Vector2[] ring)
    {
        // Sides that run on in nearly the same direction count as one, so a slightly bent edge still wins.
        var best = Vector2.Right;
        var longest = 0f;
        for (var i = 0; i < ring.Length; i++)
        {
            var direction = (ring[(i + 1) % ring.Length] - ring[i]).Normalized();
            var length = Enumerable.Range(0, ring.Length)
                .Select(k => ring[(k + 1) % ring.Length] - ring[k])
                .Where(side => Math.Abs(side.Normalized().Dot(direction)) > 0.985f)
                .Sum(side => side.Length());
            if (length > longest)
            {
                (longest, best) = (length, direction);
            }
        }

        return best;
    }
}
