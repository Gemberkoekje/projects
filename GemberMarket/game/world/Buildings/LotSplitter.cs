using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Splits a lot into a row of buildings along the street it faces. The lot's front is the run of its outline
/// nearest the faced segment's centre line, its back the rest; buildings take widths from the lot kind's
/// rules, in groups that share a style, and as much of the lot's depth as their rules give them.
/// </summary>
internal static class LotSplitter
{
    /// <summary>The buildings on a lot, left to right as seen from the street; empty when the lot has no clear front.</summary>
    public static List<BuildingPlot> Split(SelectedLot lot, Polyline street, LotRules rules, IReadOnlyDictionary<string, Finish> finishes)
    {
        ArgumentNullException.ThrowIfNull(lot);
        ArgumentNullException.ThrowIfNull(street);
        ArgumentNullException.ThrowIfNull(rules);
        if (!TryFrontAndBack(lot.Polygon, street, out var front, out var back))
        {
            GD.PushWarning($"GemberMarket world: lot '{lot.Lot.Id}' has no clear front towards '{lot.Lot.Faces}'; not built.");
            return [];
        }

        var frontLine = new Polyline(front);
        var backLine = new Polyline(back);
        var cuts = Cuts(lot.Lot.Id, frontLine.Length, rules, out var groups);
        var plots = new List<BuildingPlot>(cuts.Count);
        var scale = backLine.Length / frontLine.Length;
        for (var i = 0; i + 1 < cuts.Count; i++)
        {
            var style = BuildingStyle.Choose(rules, StableRandom.For(lot.Lot.Id, groups[i], "style"), finishes);
            var frontLeft = frontLine.PointAt(cuts[i]);
            var frontRight = frontLine.PointAt(cuts[i + 1]);
            var backLeft = backLine.PointAt(cuts[i] * scale);
            var backRight = backLine.PointAt(cuts[i + 1] * scale);
            var room = Math.Min(frontLeft.DistanceTo(backLeft), frontRight.DistanceTo(backRight)) - 0.4f;
            var depth = Math.Min(style.Depth, room);
            plots.Add(new BuildingPlot(
                lot.Lot.Id,
                i,
                frontLeft,
                frontRight,
                frontRight + ((backRight - frontRight).Normalized() * depth),
                frontLeft + ((backLeft - frontLeft).Normalized() * depth),
                i == 0,
                i + 2 == cuts.Count,
                i % 2 == 1,
                style with { Depth = depth }));
        }

        return plots;
    }

    // Where buildings start and end along the front, and which style group each building is in.
    private static List<float> Cuts(string lotId, float length, LotRules rules, out List<int> groups)
    {
        var random = StableRandom.For(lotId, 0, "split");
        var minWidth = (float)rules.Width.Min;
        var maxWidth = (float)rules.Width.Max;
        var cuts = new List<float> { 0 };
        groups = [];
        var group = -1;
        var left = 0;
        var width = 0f;
        var at = 0f;
        while (length - at > maxWidth)
        {
            if (left == 0)
            {
                group++;
                left = random.Between((int)rules.GroupSize.Min, (int)rules.GroupSize.Max);
                width = random.Range(minWidth, maxWidth);
            }

            at += width;
            cuts.Add(at);
            groups.Add(group);
            left--;
        }

        if (length - at < minWidth && cuts.Count > 1)
        {
            // Too little left for a building of its own: the last two share what remains.
            cuts.RemoveAt(cuts.Count - 1);
            cuts.Add((cuts[^1] + length) / 2);
        }

        cuts.Add(length);
        groups.Add(left > 0 ? group : group + 1);
        return cuts;
    }

    // The front is the longest run of outline points nearer the street than halfway between nearest and farthest.
    private static bool TryFrontAndBack(Vector2[] polygon, Polyline street, out List<Vector2> front, out List<Vector2> back)
    {
        var count = polygon.Length;
        var distances = polygon.Select(street.DistanceTo).ToArray();
        var cut = (distances.Min() + distances.Max()) / 2;
        var near = distances.Select(d => d < cut).ToArray();
        var bestStart = -1;
        var bestLength = 0;
        for (var i = 0; i < count; i++)
        {
            if (!near[i] || near[(i + count - 1) % count])
            {
                continue;
            }

            var run = 0;
            while (run < count && near[(i + run) % count])
            {
                run++;
            }

            if (run > bestLength)
            {
                bestStart = i;
                bestLength = run;
            }
        }

        front = [];
        back = [];
        if (bestStart < 0 || bestLength < 2 || bestLength > count - 2)
        {
            return false;
        }

        for (var k = 0; k < count; k++)
        {
            (k < bestLength ? front : back).Add(polygon[(bestStart + k) % count]);
        }

        back.Reverse();

        // Facades face the street: the right of the front's direction must point from the back towards the front.
        // Compared at the middles of the two runs, which holds for fronts curved round a square as well.
        var frontLine = new Polyline(front);
        var middle = frontLine.PointAt(frontLine.Length / 2);
        var direction = frontLine.DirectionAt(frontLine.Length / 2);
        var backLine = new Polyline(back);
        var towards = middle - backLine.PointAt(backLine.Length / 2);
        if (new Vector2(-direction.Y, direction.X).Dot(towards) < 0)
        {
            front.Reverse();
            back.Reverse();
        }

        return true;
    }
}
