using GemberMarket.Core.Map;
using GemberMarket.Core.Text;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The names of what is planned, each with what it is to become. A name stands below, above or beside its place, wherever
/// it covers the least of the others. The choice depends only on the zoom, so names don't jump while the map is dragged.
/// </summary>
public sealed class RegionLabels
{
    /// <summary>The side of a plot's letter box, in pixels.</summary>
    public const float PlotMark = 20;

    /// <summary>The height of a narrow stretch's diamond, in pixels.</summary>
    public const float NarrowMark = 12;

    private const int SubSize = 13;
    private const float Gap = 5;
    private readonly RegionArt art;
    private readonly UiText text;
    private readonly List<Name> names = [];
    private float placedAt = -1;

    /// <summary>The region's names.</summary>
    /// <param name="shared">The region, worked out for drawing.</param>
    /// <param name="texts">The view's texts.</param>
    public RegionLabels(RegionArt shared, UiText texts)
    {
        art = shared;
        text = texts;
    }

    /// <summary>Draws the names.</summary>
    /// <param name="canvas">What draws them, inside its <c>_Draw</c>.</param>
    /// <param name="view">Where the map is.</param>
    public void Draw(CanvasItem canvas, MapView view)
    {
        if (placedAt != view.Scale)
        {
            Place(view);
            placedAt = view.Scale;
        }

        foreach (var name in names)
        {
            var box = new Rect2(name.Box.Position + view.Origin, name.Box.Size);
            var ascent = name.Font.GetAscent(name.Size);
            MapText.Draw(canvas, name.Font, name.Size, new Vector2(box.GetCenter().X - (name.Width / 2), box.Position.Y + ascent), name.Title, name.Colour);
            MapText.Draw(canvas, PlanningTheme.Text, SubSize, new Vector2(box.GetCenter().X - (name.SubWidth / 2), box.End.Y - 3), name.Sub, Palette.Muted);
        }
    }

    // Positions are pixels from the map's origin, so they hold while the map moves.
    private void Place(MapView view)
    {
        names.Clear();
        var still = new MapView(view.Scale, Vector2.Zero);
        var region = still.ToScreen(art.Region);
        var taken = art.Places.SelectMany(p => p).Concat(art.Sites).Select(s => still.ToScreen(s.Bounds))
            .Concat(art.Plots.Select(p => new Rect2(still.ToScreen(p.Bounds.GetCenter()), Vector2.Zero).Grow((PlotMark / 2) + Gap)))
            .Concat(art.NarrowMarks.Select(p => new Rect2(still.ToScreen(p), Vector2.Zero).Grow((NarrowMark / 2) + Gap)))
            .Append(still.ToScreen(art.InPlay))
            .ToList();
        for (var kind = PlannedPlaceKind.City; kind <= (view.Detailed ? PlannedPlaceKind.Village : PlannedPlaceKind.Town); kind++)
        {
            for (var i = 0; i < art.Places.Count; i++)
            {
                var place = art.Plan.Places[i];
                if (place.Kind == kind)
                {
                    var (font, size, sub) = kind switch
                    {
                        PlannedPlaceKind.City => (PlanningTheme.Heading, 20, UiTextKeys.PlannedCity),
                        PlannedPlaceKind.Town => (PlanningTheme.Heading, 16, UiTextKeys.PlannedTown),
                        _ => (PlanningTheme.Text, 14, UiTextKeys.PlannedVillage),
                    };
                    Add(place.Name, text.T(sub), font, size, Palette.Ink, still.ToScreen(art.Places[i].MaxBy(s => s.Bounds.Area)!.Bounds));
                }
            }
        }

        for (var i = 0; i < art.Sites.Count; i++)
        {
            Add(art.Plan.Sites[i].Name, text.T(UiTextKeys.PlannedSite), PlanningTheme.Text, 14, Palette.Ink, still.ToScreen(art.Sites[i].Bounds));
        }

        void Add(string title, string sub, Font font, int size, Color colour, Rect2 around)
        {
            var width = font.GetStringSize(title, HorizontalAlignment.Left, -1, size).X;
            var subWidth = PlanningTheme.Text.GetStringSize(sub, HorizontalAlignment.Left, -1, SubSize).X;
            var box = new Vector2(Math.Max(width, subWidth), font.GetAscent(size) + SubSize + 4);
            var middle = around.GetCenter();
            Vector2[] spots =
            [
                new(middle.X - (box.X / 2), around.End.Y + Gap),
                new(middle.X - (box.X / 2), around.Position.Y - Gap - box.Y),
                new(around.End.X + Gap, middle.Y - (box.Y / 2)),
                new(around.Position.X - Gap - box.X, middle.Y - (box.Y / 2)),
                new(around.End.X - (box.X / 4), around.End.Y + Gap),
                new(around.Position.X - (box.X * 3 / 4), around.End.Y + Gap),
                new(around.End.X - (box.X / 4), around.Position.Y - Gap - box.Y),
                new(around.Position.X - (box.X * 3 / 4), around.Position.Y - Gap - box.Y),
            ];
            var best = spots.Select((spot, i) => (Box: new Rect2(spot, box), Cost: i * 12f))
                .MinBy(s => s.Cost + taken.Sum(t => t.Intersection(s.Box).Area) + (3 * (s.Box.Area - region.Intersection(s.Box).Area))).Box;
            names.Add(new Name(title, sub, font, size, colour, best, width, subWidth));
            taken.Add(best);
        }
    }

    private sealed record Name(string Title, string Sub, Font Font, int Size, Color Colour, Rect2 Box, float Width, float SubWidth);
}
