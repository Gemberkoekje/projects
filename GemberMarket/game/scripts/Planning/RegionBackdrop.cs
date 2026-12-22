using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Core.Text;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The region behind the map in play (<see cref="RegionPlanFile"/>): sea, ground, and everything that is planned, faded
/// where it isn't open yet. It draws again only when the view moves, never while the day runs. The small map in the
/// corner uses it too, without names.
/// </summary>
public partial class RegionBackdrop : Control
{
    private const float Veil = 0.62f;
    private const float SmallVeil = 0.35f;
    private const float FramedBelow = 0.8f;
    private const int LegendText = 14;
    private static readonly Vector2 LegendAt = new(-33_500, -15_600);
    private readonly RegionArt art;
    private readonly UiText text;
    private readonly RegionLabels labels;
    private readonly bool small;
    private MapView view = new(0.05f, Vector2.Zero);

    /// <summary>A drawing of the region.</summary>
    /// <param name="shared">The region, worked out for drawing.</param>
    /// <param name="texts">The view's texts.</param>
    /// <param name="isSmall">True for the small map: no names, marks or height lines.</param>
    public RegionBackdrop(RegionArt shared, UiText texts, bool isSmall)
    {
        ArgumentNullException.ThrowIfNull(shared);
        art = shared;
        text = texts;
        small = isSmall;
        labels = new RegionLabels(shared, texts);
        MouseFilter = MouseFilterEnum.Ignore;
        ShowBehindParent = true;
        TextureRepeat = TextureRepeatEnum.Enabled;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The smallest scale that shows the area in play at full size, set by the map; below it the area gets a frame.</summary>
    public float AreaScale { get; set; } = 0.08f;

    /// <summary>Whether the whole region is in view, which has room for the legend.</summary>
    public bool Whole { get; set; }

    /// <summary>Moves the drawing.</summary>
    /// <param name="latest">Where the map is now.</param>
    public void Show(MapView latest)
    {
        view = latest;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        DrawGround();
        DrawPlanned();
        DrawNetwork();
        DrawVeil();
        if (small)
        {
            return;
        }

        if (view.Scale < AreaScale * FramedBelow)
        {
            var frame = view.ToScreen(art.InPlay);
            DrawRect(frame, Colors.White, false, 4);
            DrawRect(frame, Palette.Green, false, 2);
            MapText.Draw(this, PlanningTheme.Heading, 17, frame.Position + new Vector2(10, 22), text.T(UiTextKeys.MapYourArea), Palette.Green);
        }

        DrawMarks();
        labels.Draw(this, view);
        if (Whole)
        {
            DrawLegend();
        }
    }

    private void DrawGround()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Palette.Sea);
        DrawTextureRect(art.Sea, view.ToScreen(art.Painted), false);
        foreach (var land in art.Land)
        {
            land.Fill(this, view, art.Ground, art.Painted, Colors.White);
            land.Outline(this, view, Palette.Coast, 1.5f);
        }

        foreach (var beach in art.Beaches)
        {
            DrawPolyline(view.ToScreen(beach), Palette.Beach, Math.Max(1, 240 * view.Scale), true);
        }

        foreach (var line in small ? [] : art.HeightLines)
        {
            DrawPolyline(view.ToScreen(line), Palette.HeightLine, 1, true);
        }

        foreach (var water in art.Water)
        {
            water.Fill(this, view, Palette.Water);

            // From far off a river would be too thin to see; on the area in play it is as wide as the map's own.
            if (view.MarkSize < 1)
            {
                water.Outline(this, view, Palette.Water, 2 * (1 - view.MarkSize));
            }
        }
    }

    private void DrawPlanned()
    {
        for (var i = 0; i < art.Places.Count; i++)
        {
            var fill = art.Plan.Places[i].Kind switch
            {
                PlannedPlaceKind.City => Palette.PlannedCity,
                PlannedPlaceKind.Town => Palette.PlannedTown,
                _ => Palette.PlannedVillage,
            };
            foreach (var shape in art.Places[i])
            {
                Hatched(shape, fill, Palette.PlannedPlaceEdge);
            }
        }

        foreach (var core in art.Cores)
        {
            core.Fill(this, view, new Color(Palette.PlannedPlaceEdge, 0.45f));
        }

        for (var i = 0; i < art.Sites.Count; i++)
        {
            var (fill, edge) = art.Plan.Sites[i].Kind switch
            {
                PlannedSiteKind.Airport => (Palette.PlannedAirport, Palette.PlannedAirportEdge),
                PlannedSiteKind.Mall => (Palette.PlannedMall, Palette.PlannedMallEdge),
                PlannedSiteKind.Greenhouses => (Palette.PlannedGreenhouses, Palette.PlannedGreenhousesEdge),
                _ => (Palette.PlannedIndustry, Palette.PlannedIndustryEdge),
            };
            Hatched(art.Sites[i], fill, edge);
        }

        foreach (var plot in art.Plots)
        {
            Hatched(plot, Palette.PlannedPlot, Palette.Green);
        }

        foreach (var runway in art.Runways)
        {
            DrawPolyline(view.ToScreen(runway), Palette.PlannedAirportEdge, Math.Max(1.2f, 60 * view.Scale), true);
        }
    }

    private void Hatched(RegionShape shape, Color fill, Color edge)
    {
        if (!view.ToScreen(shape.Bounds).Intersects(new Rect2(Vector2.Zero, Size)))
        {
            return;
        }

        shape.Fill(this, view, new Color(fill, 0.85f));
        if (!small)
        {
            var tile = RegionArt.HatchSize / view.Scale;
            shape.Fill(this, view, art.Hatching, new Rect2(Vector2.Zero, new Vector2(tile, tile)), new Color(edge, 0.45f));
        }

        shape.Outline(this, view, edge, small ? 0.6f : 1.4f);
    }

    private void DrawNetwork()
    {
        var size = small ? 0.28f : view.MarkSize;
        foreach (var railway in art.Railways)
        {
            var line = view.ToScreen(railway);
            DrawPolyline(line, Palette.Railway, 2.8f * size, true);
            if (!small)
            {
                Dashes(line, Colors.White, 1.4f * size, 5, 5);
            }
        }

        foreach (var ferry in art.Ferries)
        {
            Dashes(view.ToScreen(ferry), Palette.Ferry, 1.4f, 5, 4);
        }

        var lines = art.Roads.OrderBy(r => r.Road.RoadType == RoadType.Motorway ? 1 : 0).Select(r => (r.Road, Line: view.ToScreen(r.Line), Width: Width(r.Road) * size)).ToArray();
        foreach (var (_, line, width) in lines)
        {
            DrawPolyline(line, Palette.RoadCasing, width + Math.Min(2, width * 0.7f), true);
        }

        foreach (var (road, line, width) in lines)
        {
            DrawPolyline(line, road.RoadType == RoadType.Motorway ? Palette.Motorway : Palette.MainRoad, width, true);
        }

        if (small)
        {
            return;
        }

        foreach (var station in art.Stations)
        {
            var box = new Vector2(8, 8) * size;
            DrawRect(new Rect2(view.ToScreen(station) - (box / 2), box), Colors.White);
            DrawRect(new Rect2(view.ToScreen(station) - (box / 2), box), Palette.Railway, false, 1.5f);
        }
    }

    // A narrow stretch looks narrow; a provincial road with two lanes each way a little wider than the others.
    private static float Width(PlannedRoad road) => (road.RoadType, road.Narrow, road.LanesPerDirection) switch
    {
        (RoadType.Motorway, true, _) => 3.6f,
        (RoadType.Motorway, _, _) => 6,
        (_, _, > 1) => 5,
        _ => 4,
    };

    // What isn't open yet is faded: everything but the area in play.
    private void DrawVeil()
    {
        var colour = new Color(Palette.Paper, small ? SmallVeil : Veil);
        var open = view.ToScreen(art.InPlay);
        var top = Math.Clamp(open.Position.Y, 0, Size.Y);
        var bottom = Math.Clamp(open.End.Y, 0, Size.Y);
        var left = Math.Clamp(open.Position.X, 0, Size.X);
        var right = Math.Clamp(open.End.X, 0, Size.X);
        DrawRect(new Rect2(0, 0, Size.X, top), colour);
        DrawRect(new Rect2(0, bottom, Size.X, Size.Y - bottom), colour);
        DrawRect(new Rect2(0, top, left, bottom - top), colour);
        DrawRect(new Rect2(right, top, Size.X - right, bottom - top), colour);
    }

    private void DrawMarks()
    {
        foreach (var mark in art.NarrowMarks)
        {
            NarrowMark(view.ToScreen(mark));
        }

        for (var i = 0; i < art.Plots.Count; i++)
        {
            PlotMark(view.ToScreen(art.Plots[i].Bounds.GetCenter()), art.Plan.Plots[i].Name);
        }
    }

    private void NarrowMark(Vector2 at)
    {
        const float radius = RegionLabels.NarrowMark / 2;
        Vector2[] corners = [at + new Vector2(0, -radius), at + new Vector2(radius, 0), at + new Vector2(0, radius), at + new Vector2(-radius, 0)];
        DrawColoredPolygon(corners, Colors.White);
        DrawPolyline([.. corners, corners[0]], Palette.Muted, 1.8f, true);
    }

    private void PlotMark(Vector2 at, string name)
    {
        var box = new Rect2(at - new Vector2(RegionLabels.PlotMark / 2, RegionLabels.PlotMark / 2), new Vector2(RegionLabels.PlotMark, RegionLabels.PlotMark));
        DrawRect(box, Palette.Panel);
        DrawRect(box, Palette.Green, false, 2);
        DrawString(PlanningTheme.Heading, new Vector2(box.Position.X, at.Y + 5), name, HorizontalAlignment.Center, RegionLabels.PlotMark, 14, Palette.Green);
    }

    // In the open sea, where the whole region leaves room.
    private void DrawLegend()
    {
        var at = view.ToScreen(LegendAt);
        var swatch = new Rect2(at, new Vector2(20, 14));
        DrawRect(swatch, new Color(Palette.PlannedCity, 0.6f));
        DrawTextureRectRegion(art.Hatching, swatch, new Rect2(0, 0, 80, 56), new Color(Palette.PlannedPlaceEdge, 0.6f));
        DrawRect(swatch, Palette.PlannedPlaceEdge, false, 1.4f);
        LegendLine(at, 0, UiTextKeys.LegendPlanned);
        PlotMark(at + new Vector2(10, 35), "A");
        LegendLine(at, 1, UiTextKeys.LegendPlot);
        NarrowMark(at + new Vector2(10, 63));
        LegendLine(at, 2, UiTextKeys.LegendNarrow);
    }

    private void LegendLine(Vector2 at, int row, string key) =>
        DrawString(PlanningTheme.Text, at + new Vector2(28, 12 + (row * 28)), text.T(key), HorizontalAlignment.Left, -1, LegendText, Palette.Ink);

    private void Dashes(Vector2[] line, Color colour, float width, float on, float off)
    {
        var pieces = new List<Vector2>();
        var along = 0f;
        for (var i = 1; i < line.Length; i++)
        {
            var length = line[i - 1].DistanceTo(line[i]);
            if (length <= 0)
            {
                continue;
            }

            for (var from = 0f; from < length;)
            {
                var into = along % (on + off);
                var step = Math.Min(length - from, Math.Max(0.01f, (into < on ? on : on + off) - into));
                if (into < on)
                {
                    pieces.Add(line[i - 1].Lerp(line[i], from / length));
                    pieces.Add(line[i - 1].Lerp(line[i], (from + step) / length));
                }

                from += step;
                along += step;
            }
        }

        if (pieces.Count > 1)
        {
            DrawMultiline(pieces.ToArray(), colour, width, true);
        }
    }
}
