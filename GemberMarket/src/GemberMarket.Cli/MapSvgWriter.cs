using System.Globalization;
using System.Security;
using System.Text;
using GemberMarket.Core.Content;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Map;

namespace GemberMarket.Cli;

/// <summary>
/// Draws a map as SVG to check it by eye (BUILD_BRIEF §8.6): areas, lots, roads by type and width,
/// one-way arrows, access-restricted streets, nodes, sites and street names, with a 100 m scale bar.
/// One SVG unit is one metre.
/// </summary>
internal static class MapSvgWriter
{
    private const double Margin = 40;
    private const double LaneWidth = 3.2;
    private const double BikeLaneWidth = 1.8;

    public static string Write(RoadMap map)
    {
        var file = map.File;
        var points = file.Nodes.Select(n => new MapPoint(n.X, n.Y))
            .Concat(file.Areas.SelectMany(a => a.Polygon))
            .Concat(file.Lots.SelectMany(l => l.Polygon))
            .Concat(file.Segments.SelectMany(s => s.Bends))
            .ToList();
        var minX = points.Min(p => p.X) - Margin;
        var minY = points.Min(p => p.Y) - Margin - 30;
        var width = points.Max(p => p.X) + Margin - minX;
        var height = points.Max(p => p.Y) + Margin + 30 - minY;

        var svg = new StringBuilder();
        svg.Append(Invariant($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{F(minX)} {F(minY)} {F(width)} {F(height)}\" width=\"{F(width * 2)}\" height=\"{F(height * 2)}\" font-family=\"Inter, Arial, sans-serif\">\n"));
        svg.Append(Invariant($"<rect x=\"{F(minX)}\" y=\"{F(minY)}\" width=\"{F(width)}\" height=\"{F(height)}\" fill=\"#eeeae2\"/>\n"));

        foreach (var area in file.Areas.OrderBy(a => a.Kind == AreaKind.Water ? 1 : 0))
        {
            svg.Append(Invariant($"<polygon points=\"{Points(area.Polygon)}\" fill=\"{AreaColour(area.Kind)}\"><title>{Escape(area.Id)} ({area.Kind})</title></polygon>\n"));
        }

        foreach (var lot in file.Lots)
        {
            svg.Append(Invariant($"<polygon points=\"{Points(lot.Polygon)}\" fill=\"{LotColour(lot.Kind)}\" stroke=\"#8c8270\" stroke-width=\"0.6\"><title>{Escape(lot.Id)} ({lot.Kind}, faces {Escape(lot.Faces)})</title></polygon>\n"));
        }

        for (var s = 0; s < map.SegmentCount; s++)
        {
            var segment = map.Segment(s);
            svg.Append(Invariant($"<polyline points=\"{Points(map.CentreLine(s))}\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"{F(RoadWidth(segment) + 2)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>\n"));
        }

        for (var s = 0; s < map.SegmentCount; s++)
        {
            var segment = map.Segment(s);
            var line = Points(map.CentreLine(s));
            svg.Append(Invariant($"<polyline points=\"{line}\" fill=\"none\" stroke=\"{RoadColour(segment.RoadType)}\" stroke-width=\"{F(RoadWidth(segment))}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><title>{Escape(segment.Id)}: {Escape(segment.Name)}, {segment.RoadType}, {map.SegmentLength(s):0} m</title></polyline>\n"));
            if (segment.Access.ZeroEmissionOnly || segment.Access.MaxSize != SizeClass.L || segment.Access.Hours.Count > 0)
            {
                svg.Append(Invariant($"<polyline points=\"{line}\" fill=\"none\" stroke=\"#2F8A57\" stroke-width=\"1.2\" stroke-dasharray=\"4 3\"/>\n"));
            }

            if (segment.BikeLane)
            {
                svg.Append(Invariant($"<polyline points=\"{line}\" fill=\"none\" stroke=\"#a5503c\" stroke-width=\"0.8\" stroke-dasharray=\"1 2\"/>\n"));
            }

            DrawArrows(svg, map, s, segment);
        }

        for (var n = 0; n < map.NodeCount; n++)
        {
            var p = map.NodePosition(n);
            svg.Append(Invariant($"<circle cx=\"{F(p.X)}\" cy=\"{F(p.Y)}\" r=\"2\" fill=\"#1b2a25\"><title>{Escape(file.Nodes[n].Id)}</title></circle>\n"));
        }

        DrawStreetNames(svg, map);
        DrawAreaNames(svg, file);
        DrawSites(svg, map, file);

        var barX = minX + 16;
        var barY = minY + height - 14;
        svg.Append(Invariant($"<path d=\"M{F(barX)} {F(barY)}h100\" stroke=\"#1b2a25\" stroke-width=\"2\"/>"));
        svg.Append(Invariant($"<text x=\"{F(barX + 104)}\" y=\"{F(barY + 3)}\" font-size=\"9\" fill=\"#1b2a25\">100 m</text>\n"));
        svg.Append(Invariant($"<text x=\"{F(minX + 16)}\" y=\"{F(minY + 22)}\" font-size=\"14\" font-weight=\"600\" fill=\"#1F5C4A\">{Escape(file.Name)} ({Escape(file.Id)}){(file.Placeholder ? " · placeholder" : "")}</text>\n"));
        svg.Append(Invariant($"<text x=\"{F(minX + 16)}\" y=\"{F(minY + 36)}\" font-size=\"8\" fill=\"#44524c\">dashed green: restricted access · dotted brown: bike lane · arrows: one-way</text>\n"));
        svg.Append("</svg>\n");
        return svg.ToString();
    }

    private static void DrawArrows(StringBuilder svg, RoadMap map, int s, MapSegment segment)
    {
        if (!segment.OneWay)
        {
            return;
        }

        var length = map.SegmentLength(s);
        var count = Math.Max(1, (int)(length / 60));
        for (var i = 0; i < count; i++)
        {
            var pose = map.PoseAt(s, (i + 0.5) / count);
            var angle = Math.Atan2(pose.DirectionY, pose.DirectionX) * 180 / Math.PI;
            svg.Append(Invariant($"<path d=\"M-3 -2.5L2 0L-3 2.5\" fill=\"none\" stroke=\"#1b2a25\" stroke-width=\"1\" transform=\"translate({F(pose.Position.X)} {F(pose.Position.Y)}) rotate({F(angle)})\"/>\n"));
        }
    }

    // One label per street name, on its longest segment, turned to read left to right.
    private static void DrawStreetNames(StringBuilder svg, RoadMap map)
    {
        var longest = Enumerable.Range(0, map.SegmentCount)
            .GroupBy(s => map.Segment(s).Name, StringComparer.Ordinal)
            .Select(g => g.MaxBy(map.SegmentLength));
        foreach (var s in longest)
        {
            var pose = map.PoseAt(s, 0.5);
            var angle = Math.Atan2(pose.DirectionY, pose.DirectionX) * 180 / Math.PI;
            if (angle > 90 || angle <= -90)
            {
                angle += 180;
            }

            svg.Append(Invariant($"<text transform=\"translate({F(pose.Position.X)} {F(pose.Position.Y)}) rotate({F(angle)})\" dy=\"-5\" text-anchor=\"middle\" font-size=\"7\" fill=\"#1b2a25\" paint-order=\"stroke\" stroke=\"#ffffff\" stroke-width=\"2\">{Escape(map.Segment(s).Name)}</text>\n"));
        }
    }

    private static void DrawAreaNames(StringBuilder svg, MapFile file)
    {
        foreach (var area in file.Areas.Where(a => a.Name.Length > 0 && a.Kind == AreaKind.Water))
        {
            var x = area.Polygon.Average(p => p.X);
            var y = area.Polygon.Average(p => p.Y);
            var wide = area.Polygon.Max(p => p.X) - area.Polygon.Min(p => p.X) >= area.Polygon.Max(p => p.Y) - area.Polygon.Min(p => p.Y);
            svg.Append(Invariant($"<text transform=\"translate({F(x)} {F(y)}) rotate({(wide ? 0 : 90)})\" dy=\"2.5\" text-anchor=\"middle\" font-size=\"7\" font-style=\"italic\" fill=\"#3d6f99\">{Escape(area.Name)}</text>\n"));
        }
    }

    private static void DrawSites(StringBuilder svg, RoadMap map, MapFile file)
    {
        foreach (var site in file.Sites)
        {
            map.TryGetNode(site.Node, out var node);
            var p = map.NodePosition(node);
            svg.Append(Invariant($"<circle cx=\"{F(p.X)}\" cy=\"{F(p.Y)}\" r=\"4.5\" fill=\"#E8772E\" stroke=\"#ffffff\" stroke-width=\"1.2\"><title>{Escape(site.Id)}</title></circle>\n"));
            svg.Append(Invariant($"<text x=\"{F(p.X)}\" y=\"{F(p.Y + 40)}\" text-anchor=\"middle\" font-size=\"8\" font-weight=\"600\" fill=\"#1F5C4A\" paint-order=\"stroke\" stroke=\"#ffffff\" stroke-width=\"2.5\">{Escape(site.Name)}</text>\n"));
        }
    }

    private static double RoadWidth(MapSegment segment)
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
