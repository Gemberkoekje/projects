using GemberMarket.Presentation.World.Rules;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Finds bridges from geometry: the map has no bridge flag, so wherever a selected segment's centre line runs
/// over a water polygon, that stretch becomes a bridge.
/// </summary>
internal static class BridgeFinder
{
    private const float Step = 0.5f;

    /// <summary>Every bridge in the selection, in segment order.</summary>
    public static List<BridgeSpan> Find(MapSelection map, StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        var spans = new List<BridgeSpan>();
        var landing = (float)rules.Bridge.Landing;
        foreach (var segment in map.Segments)
        {
            var line = segment.Line;
            var profile = RoadProfile.Of(segment.Record, rules);
            foreach (var (from, to) in WaterRuns(map, segment))
            {
                if (to - from < 1.5f)
                {
                    continue;
                }

                var start = line.PointAt(from - landing);
                var end = line.PointAt(to + landing);
                var waterFrom = start.DistanceTo(line.PointAt(from));
                var waterTo = start.DistanceTo(line.PointAt(to));
                var halfWidth = profile.OuterHalf + (float)rules.Bridge.Footway;
                spans.Add(new BridgeSpan(segment, start, end, waterFrom, waterTo, halfWidth, profile));
            }
        }

        return spans;
    }

    private static List<(float From, float To)> WaterRuns(MapSelection map, SelectedSegment segment)
    {
        var line = segment.Line;
        var runs = new List<(float, float)>();
        var wet = map.InWater(line.PointAt(0));
        var start = 0f;
        for (var s = Step; s < line.Length + Step; s += Step)
        {
            var at = Math.Min(s, line.Length);
            var nowWet = map.InWater(line.PointAt(at));
            if (nowWet == wet)
            {
                continue;
            }

            var edge = Refine(map, line, at - Step, at, wet);
            if (nowWet)
            {
                start = edge;
            }
            else
            {
                runs.Add((start, edge));
            }

            wet = nowWet;
        }

        if (wet)
        {
            runs.Add((start, line.Length));
        }

        return runs;
    }

    // Bisects between a point that is (wet) and one that isn't, to a few centimetres.
    private static float Refine(MapSelection map, Geometry.Polyline line, float a, float b, bool wetAtA)
    {
        for (var i = 0; i < 6; i++)
        {
            var mid = (a + b) / 2;
            if (map.InWater(line.PointAt(mid)) == wetAtA)
            {
                a = mid;
            }
            else
            {
                b = mid;
            }
        }

        return (a + b) / 2;
    }
}
