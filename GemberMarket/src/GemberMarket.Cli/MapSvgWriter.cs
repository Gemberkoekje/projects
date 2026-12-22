using System.Globalization;
using System.Security;
using System.Text;
using GemberMarket.Core.Content;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Map;

namespace GemberMarket.Cli;

/// <summary>
/// Draws a map as SVG to check it by eye (BUILD_BRIEF §8.6): areas, lots, roads by type and width,
/// one-way arrows, access-restricted streets, nodes, sites and street names, with a scale bar. One SVG
/// unit is one metre. The picture is at most <see cref="MaximumPixels"/> across: a close-up of one area
/// is drawn at 2 pixels per metre, the whole region smaller, with roads, labels and markers kept at a
/// legible size in pixels.
/// </summary>
internal sealed class MapSvgWriter
{
    private const double MaximumPixels = 2400;
    private const double CloseUpScale = 2;
    private const double LaneWidth = 3.2;
    private const double BikeLaneWidth = 1.8;
    private readonly RoadMap map;
    private readonly double scale;
    private readonly StringBuilder svg = new();

    private MapSvgWriter(RoadMap map, double scale)
    {
        this.map = map;
        this.scale = scale;
    }

    /// <summary>Draws the whole map, or a close-up of one area and its surroundings.</summary>
    /// <param name="map">The map.</param>
    /// <param name="areaId">The id of the area to draw a close-up of; "" for the whole map.</param>
    /// <returns>The SVG document.</returns>
    public static string Write(RoadMap map, string areaId)
    {
        var file = map.File;
        IEnumerable<MapPoint> points;
        double margin;
        if (areaId.Length > 0)
        {
            var area = file.Areas.FirstOrDefault(a => a.Id == areaId)
                ?? throw new ArgumentException($"The map has no area '{areaId}'.", nameof(areaId));
            points = area.Polygon;
            margin = 120;
        }
        else
        {
            points = file.Nodes.Select(n => new MapPoint(n.X, n.Y))
                .Concat(file.Areas.SelectMany(a => a.Polygon))
                .Concat(file.Lots.SelectMany(l => l.Polygon))
                .Concat(file.Segments.SelectMany(s => s.Bends));
            margin = 0;
        }

        var all = points.ToList();
        var minX = all.Min(p => p.X);
        var minY = all.Min(p => p.Y);
        var maxX = all.Max(p => p.X);
        var maxY = all.Max(p => p.Y);
        var scale = Math.Min(CloseUpScale, MaximumPixels / Math.Max(maxX - minX + 2 * margin, maxY - minY + 2 * margin));
        var writer = new MapSvgWriter(map, scale);
        var pad = writer.Px(areaId.Length > 0 ? 40 : 110);
        return writer.Draw(minX - margin - pad, minY - margin - pad - writer.Px(50), maxX - minX + 2 * (margin + pad), maxY - minY + 2 * (margin + pad) + writer.Px(50));
    }

    private string Draw(double minX, double minY, double width, double height)
    {
        var file = map.File;
        svg.Append(Invariant($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{F(minX)} {F(minY)} {F(width)} {F(height)}\" width=\"{F(width * scale)}\" height=\"{F(height * scale)}\" font-family=\"Inter, Arial, sans-serif\">\n"));
        svg.Append(Invariant($"<rect x=\"{F(minX)}\" y=\"{F(minY)}\" width=\"{F(width)}\" height=\"{F(height)}\" fill=\"#eeeae2\"/>\n"));

        foreach (var area in file.Areas.OrderBy(a => a.Kind == AreaKind.Water ? 1 : 0))
        {
            svg.Append(Invariant($"<polygon points=\"{Points(area.Polygon)}\" fill=\"{AreaColour(area.Kind)}\"><title>{Escape(area.Id)} ({area.Kind})</title></polygon>\n"));
        }

        foreach (var lot in file.Lots)
        {
            svg.Append(Invariant($"<polygon points=\"{Points(lot.Polygon)}\" fill=\"{LotColour(lot.Kind)}\" stroke=\"#8c8270\" stroke-width=\"{F(Math.Max(0.6, Px(0.5)))}\"><title>{Escape(lot.Id)} ({lot.Kind}, faces {Escape(lot.Faces)})</title></polygon>\n"));
        }

        for (var s = 0; s < map.SegmentCount; s++)
        {
            var segment = map.Segment(s);
            svg.Append(Invariant($"<polyline points=\"{Points(map.CentreLine(s))}\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"{F(RoadWidth(segment) + Math.Max(2, Px(1.5)))}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>\n"));
        }

        for (var s = 0; s < map.SegmentCount; s++)
        {
            var segment = map.Segment(s);
            var line = Points(map.CentreLine(s));
            var speed = segment.SpeedLimit > 0 ? Invariant($", {segment.SpeedLimit} km/h") : "";
            svg.Append(Invariant($"<polyline points=\"{line}\" fill=\"none\" stroke=\"{RoadColour(segment.RoadType)}\" stroke-width=\"{F(RoadWidth(segment))}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><title>{Escape(segment.Id)}: {Escape(segment.Name)}, {segment.RoadType}{speed}, {map.SegmentLength(s):0} m</title></polyline>\n"));
            if (segment.Access.ZeroEmissionOnly || segment.Access.MaxSize != SizeClass.L || segment.Access.Hours.Count > 0)
            {
                svg.Append(Invariant($"<polyline points=\"{line}\" fill=\"none\" stroke=\"#2F8A57\" stroke-width=\"{F(Math.Max(1.2, Px(1)))}\" stroke-dasharray=\"{F(Math.Max(4, Px(4)))} {F(Math.Max(3, Px(3)))}\"/>\n"));
            }

            if (segment.BikeLane)
            {
                svg.Append(Invariant($"<polyline points=\"{line}\" fill=\"none\" stroke=\"#a5503c\" stroke-width=\"{F(Math.Max(0.8, Px(0.6)))}\" stroke-dasharray=\"{F(Math.Max(1, Px(1)))} {F(Math.Max(2, Px(2)))}\"/>\n"));
            }

            DrawArrows(s, segment);
        }

        for (var n = 0; n < map.NodeCount; n++)
        {
            var p = map.NodePosition(n);
            svg.Append(Invariant($"<circle cx=\"{F(p.X)}\" cy=\"{F(p.Y)}\" r=\"{F(Math.Max(2, Px(1.5)))}\" fill=\"#1b2a25\"><title>{Escape(file.Nodes[n].Id)}</title></circle>\n"));
        }

        DrawAreaNames(file);
        DrawStreetNames();
        DrawSites(file);

        var bar = ScaleBar();
        var barX = minX + Px(16);
        var barY = minY + height - Px(14);
        svg.Append(Invariant($"<path d=\"M{F(barX)} {F(barY)}h{F(bar)}\" stroke=\"#1b2a25\" stroke-width=\"{F(Px(3))}\"/>"));
        svg.Append(Invariant($"<text x=\"{F(barX + bar + Px(8))}\" y=\"{F(barY + Px(5))}\" font-size=\"{F(Px(16))}\" fill=\"#1b2a25\">{(bar >= 1000 ? Invariant($"{bar / 1000:0} km") : Invariant($"{bar:0} m"))}</text>\n"));
        svg.Append(Invariant($"<text x=\"{F(minX + Px(16))}\" y=\"{F(minY + Px(30))}\" font-size=\"{F(Px(26))}\" font-weight=\"600\" fill=\"#1F5C4A\">{Escape(file.Name)} ({Escape(file.Id)}){(file.Placeholder ? " · placeholder" : "")}</text>\n"));
        svg.Append(Invariant($"<text x=\"{F(minX + Px(16))}\" y=\"{F(minY + Px(54))}\" font-size=\"{F(Px(15))}\" fill=\"#44524c\">dashed green: restricted access · dotted brown: bike lane · arrows: one-way · hover a road for its id, type and length</text>\n"));
        svg.Append("</svg>\n");
        return svg.ToString();
    }

    // A round length for the scale bar, about 100 to 250 pixels long.
    private double ScaleBar()
    {
        double[] lengths = [10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000];
        return lengths.FirstOrDefault(l => l * scale >= 100, lengths[^1]);
    }

    // A size in pixels, as metres at this picture's scale.
    private double Px(double pixels) => pixels / scale;

    private void DrawArrows(int s, MapSegment segment)
    {
        if (!segment.OneWay)
        {
            return;
        }

        var length = map.SegmentLength(s);
        var count = Math.Max(1, (int)(length * scale / 120));
        var size = Math.Max(1, Px(2));
        for (var i = 0; i < count; i++)
        {
            var pose = map.PoseAt(s, (i + 0.5) / count);
            var angle = Math.Atan2(pose.DirectionY, pose.DirectionX) * 180 / Math.PI;
            svg.Append(Invariant($"<path d=\"M-3 -2.5L2 0L-3 2.5\" fill=\"none\" stroke=\"#1b2a25\" stroke-width=\"1\" transform=\"translate({F(pose.Position.X)} {F(pose.Position.Y)}) rotate({F(angle)}) scale({F(size)})\"/>\n"));
        }
    }

    // One label per street name, on its longest segment, turned to read left to right; left out where
    // the segment is too short in the picture to carry it.
    private void DrawStreetNames()
    {
        var size = Px(12);
        var longest = Enumerable.Range(0, map.SegmentCount)
            .GroupBy(s => map.Segment(s).Name, StringComparer.Ordinal)
            .Select(g => g.MaxBy(map.SegmentLength));
        foreach (var s in longest)
        {
            var name = map.Segment(s).Name;
            if (map.SegmentLength(s) < name.Length * size * 0.6 + Px(40))
            {
                continue;
            }

            var pose = map.PoseAt(s, 0.5);
            var angle = Math.Atan2(pose.DirectionY, pose.DirectionX) * 180 / Math.PI;
            if (angle > 90 || angle <= -90)
            {
                angle += 180;
            }

            svg.Append(Invariant($"<text transform=\"translate({F(pose.Position.X)} {F(pose.Position.Y)}) rotate({F(angle)})\" dy=\"{F(-Math.Max(5, RoadWidth(map.Segment(s)) / 2 + Px(3)))}\" text-anchor=\"middle\" font-size=\"{F(size)}\" fill=\"#1b2a25\" paint-order=\"stroke\" stroke=\"#ffffff\" stroke-width=\"{F(Px(3))}\">{Escape(name)}</text>\n"));
        }
    }

    // One label per named area (water, parks, neighbourhoods, villages), inside its largest piece: along
    // the bank where the water is narrow, level where there is room. Left out when the area is too
    // small in the picture to carry it.
    private void DrawAreaNames(MapFile file)
    {
        var size = Px(13);
        var largest = file.Areas
            .Where(a => a.Name.Length > 0 && a.Kind is not AreaKind.OldTown and not AreaKind.Square)
            .GroupBy(a => a.Name, StringComparer.Ordinal)
            .Select(g => g.OrderByDescending(a => Math.Abs(SignedArea(a.Polygon))).First());
        foreach (var area in largest)
        {
            var width = area.Polygon.Max(p => p.X) - area.Polygon.Min(p => p.X);
            var height = area.Polygon.Max(p => p.Y) - area.Polygon.Min(p => p.Y);
            if (Math.Max(width, height) < area.Name.Length * size * 0.6)
            {
                continue;
            }

            var (spot, angle) = LabelSpot(area.Polygon);
            var colour = area.Kind switch
            {
                AreaKind.Water => "#3d6f99",
                AreaKind.Park => "#4f7a3a",
                _ => "#6b6252",
            };
            var weight = area.Kind is AreaKind.Water or AreaKind.Park ? "normal" : "600";
            svg.Append(Invariant($"<text transform=\"translate({F(spot.X)} {F(spot.Y)}) rotate({F(angle)})\" dy=\"{F(size * 0.35)}\" text-anchor=\"middle\" font-size=\"{F(size)}\" font-style=\"italic\" font-weight=\"{weight}\" fill=\"{colour}\">{Escape(area.Name)}</text>\n"));
        }
    }

    // The point inside the polygon furthest from its edges (to the nearest metre), nearest the middle
    // among equals, found on a 2 m grid; turned along the nearest edge when that edge is close.
    private (MapPoint Spot, double Angle) LabelSpot(IReadOnlyList<MapPoint> polygon)
    {
        var step = Math.Max(2, Math.Max(polygon.Max(p => p.X) - polygon.Min(p => p.X), polygon.Max(p => p.Y) - polygon.Min(p => p.Y)) / 150);
        var levelClearance = Px(50);
        var middle = new MapPoint(polygon.Average(p => p.X), polygon.Average(p => p.Y));
        var spot = polygon[0];
        var bestScore = double.MinValue;
        var bestClearance = 0.0;
        var bestEdge = 0;
        for (var x = polygon.Min(p => p.X); x <= polygon.Max(p => p.X); x += step)
        {
            for (var y = polygon.Min(p => p.Y); y <= polygon.Max(p => p.Y); y += step)
            {
                var candidate = new MapPoint(x, y);
                if (!Contains(polygon, candidate))
                {
                    continue;
                }

                var (clearance, edge) = NearestEdge(polygon, candidate);
                var score = Math.Floor(clearance / step) * 100_000_000 - candidate.DistanceTo(middle);
                if (score > bestScore)
                {
                    (spot, bestScore, bestClearance, bestEdge) = (candidate, score, clearance, edge);
                }
            }
        }

        if (bestClearance >= levelClearance)
        {
            return (spot, 0);
        }

        var from = polygon[bestEdge];
        var to = polygon[(bestEdge + 1) % polygon.Count];
        var angle = Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI;
        if (angle > 90)
        {
            angle -= 180;
        }
        else if (angle <= -90)
        {
            angle += 180;
        }

        return (spot, angle);
    }

    private static bool Contains(IReadOnlyList<MapPoint> polygon, MapPoint point)
    {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[i];
            var b = polygon[j];
            if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static (double Distance, int Edge) NearestEdge(IReadOnlyList<MapPoint> polygon, MapPoint point)
    {
        var nearest = double.MaxValue;
        var edge = 0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var lengthSquared = dx * dx + dy * dy;
            var t = lengthSquared == 0 ? 0 : Math.Clamp(((point.X - a.X) * dx + (point.Y - a.Y) * dy) / lengthSquared, 0, 1);
            var distance = point.DistanceTo(new MapPoint(a.X + t * dx, a.Y + t * dy));
            if (distance < nearest)
            {
                (nearest, edge) = (distance, i);
            }
        }

        return (nearest, edge);
    }

    private static double SignedArea(IReadOnlyList<MapPoint> polygon)
    {
        var sum = 0.0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            sum += a.X * b.Y - b.X * a.Y;
        }

        return sum / 2;
    }

    private void DrawSites(MapFile file)
    {
        foreach (var site in file.Sites)
        {
            map.TryGetNode(site.Node, out var node);
            var p = map.NodePosition(node);
            var colour = site.Kind == SiteKind.Depot ? "#1b2a25" : "#E8772E";
            svg.Append(Invariant($"<circle cx=\"{F(p.X)}\" cy=\"{F(p.Y)}\" r=\"{F(Math.Max(4.5, Px(5)))}\" fill=\"{colour}\" stroke=\"#ffffff\" stroke-width=\"{F(Math.Max(1.2, Px(1.5)))}\"><title>{Escape(site.Id)} ({site.Kind})</title></circle>\n"));
            svg.Append(Invariant($"<text x=\"{F(p.X)}\" y=\"{F(p.Y + Math.Max(40, Px(22)))}\" text-anchor=\"middle\" font-size=\"{F(Px(14))}\" font-weight=\"600\" fill=\"#1F5C4A\" paint-order=\"stroke\" stroke=\"#ffffff\" stroke-width=\"{F(Px(3.5))}\">{Escape(site.Name)}</text>\n"));
        }
    }

    private double RoadWidth(MapSegment segment) => Math.Max(RoadWidthMetres(segment), Px(MinimumPixels(segment.RoadType)));

    private static double MinimumPixels(RoadType type) => type switch
    {
        RoadType.Motorway => 5,
        RoadType.MainRoad => 3.5,
        RoadType.CityStreet => 2,
        _ => 1.5,
    };

    private static double RoadWidthMetres(MapSegment segment)
    {
        var directions = segment.OneWay ? 1 : 2;
        var width = segment.LanesPerDirection * directions * LaneWidth;
        if (segment.BikeLane)
        {
            width += directions * BikeLaneWidth;
        }

        return segment.RoadType == RoadType.Motorway ? width + 4 : width;
    }

    private static string RoadColour(RoadType type) => type switch
    {
        RoadType.Motorway => "#e0a03a",
        RoadType.MainRoad => "#f2d27a",
        RoadType.CityStreet => "#fbfaf6",
        RoadType.OldTown => "#ece3cf",
        _ => "#ff00ff",
    };

    private static string AreaColour(AreaKind kind) => kind switch
    {
        AreaKind.OldTown => "#e6dfd2",
        AreaKind.Suburb => "#e8ebdd",
        AreaKind.Village => "#e9e4d7",
        AreaKind.Park => "#d4e6c4",
        AreaKind.Water => "#aecbe4",
        AreaKind.BusinessPark => "#e6e3dc",
        AreaKind.Rural => "#e1e9cf",
        AreaKind.Square => "#d9d0bf",
        AreaKind.Beach => "#efe2bd",
        AreaKind.Dunes => "#dcdcb4",
        AreaKind.Yard => "#d6d3cc",
        AreaKind.CarPark => "#d3d4d6",
        _ => "#ff00ff",
    };

    private static string LotColour(LotKind kind) => kind switch
    {
        LotKind.Terrace => "#c98f6f",
        LotKind.ShopWithHomes => "#d7a77f",
        LotKind.CanalHouse => "#b5715a",
        LotKind.BigBox => "#b9b6ad",
        LotKind.Office => "#a9b3b8",
        LotKind.Depot => "#9aa39b",
        LotKind.Store => "#1F5C4A",
        _ => "#ff00ff",
    };

    private static string Points(IEnumerable<MapPoint> points) =>
        string.Join(' ', points.Select(p => $"{F(p.X)},{F(p.Y)}"));

    private static string Points(ReadOnlySpan<MapPoint> points)
    {
        var text = new StringBuilder();
        foreach (var p in points)
        {
            text.Append(text.Length > 0 ? " " : "").Append(F(p.X)).Append(',').Append(F(p.Y));
        }

        return text.ToString();
    }

    private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    private static string Escape(string text) => SecurityElement.Escape(text) ?? "";
}
