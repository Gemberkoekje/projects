using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Map;
using GemberMarket.Core.Projections;
using GemberMarket.Core.Text;
using GemberMarket.Core.Visual;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The flat map (S3): the road graph, the depot and the scenario's stores, the selected trip's stops in order, the
/// road colours of the traffic while the day runs, and the vans as dots with a label. Wheel to zoom, drag to pan.
/// It opens on the area in play; the region round it, which is only planned, lies faded behind it, with a small map and
/// two buttons to go there and back.
/// </summary>
public partial class PlanMap : Control
{
    private const float VanRadius = 8;
    private const float SiteRadius = 9;
    private const int LocalSpeed = 30;
    private const float LocalMetres = 9;
    private const float ClosestZoom = 12;
    private const float Margin = 16;
    private readonly RoadMap map;
    private readonly UiText text;
    private readonly FrameBuffer frames;
    private readonly Vector2[][] centreLines;
    private readonly Rect2 bounds;
    private readonly Rect2 region;
    private readonly RegionBackdrop backdrop;
    private readonly MiniMap miniMap;
    private readonly Button areaButton;
    private readonly Button regionButton;
    private PlanView view;
    private float zoom = 1;
    private Vector2 pan;
    private bool dragging;

    /// <summary>A map of the region.</summary>
    /// <param name="roadMap">The map in play.</param>
    /// <param name="plan">The region round it.</param>
    /// <param name="texts">The view's texts.</param>
    /// <param name="buffer">The frame buffer the vans are drawn from.</param>
    /// <param name="first">The day's first view.</param>
    public PlanMap(RoadMap roadMap, RegionPlanFile plan, UiText texts, FrameBuffer buffer, PlanView first)
    {
        ArgumentNullException.ThrowIfNull(roadMap);
        map = roadMap;
        text = texts;
        frames = buffer;
        view = first;
        centreLines = new Vector2[map.SegmentCount][];
        for (var s = 0; s < map.SegmentCount; s++)
        {
            var line = map.CentreLine(s);
            var points = new Vector2[line.Length];
            for (var i = 0; i < line.Length; i++)
            {
                points[i] = new Vector2((float)line[i].X, (float)line[i].Y);
            }

            centreLines[s] = points;
        }

        var art = new RegionArt(plan, map);
        bounds = art.InPlay;
        region = art.Region;
        backdrop = new RegionBackdrop(art, text, false);
        miniMap = new MiniMap(art, map, text) { Position = new Vector2(Margin, Margin) };
        areaButton = PlanningTheme.ChoiceButton(text.T(UiTextKeys.MapYourArea), ShowArea);
        regionButton = PlanningTheme.ChoiceButton(text.T(UiTextKeys.MapWholeRegion), ShowRegion);
        var buttons = new HBoxContainer { GrowHorizontal = GrowDirection.Begin, GrowVertical = GrowDirection.Begin };
        buttons.AddChild(areaButton);
        buttons.AddChild(regionButton);
        AddChild(backdrop);
        AddChild(miniMap);
        AddChild(buttons);
        buttons.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, (int)Margin);
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        miniMap.Picked += CentreOn;
        Resized += OnResized;
    }

    /// <summary>The trip whose stops are drawn, or empty.</summary>
    public string SelectedTrip { get; set; } = "";

    /// <summary>Shows the area in play, as large as it fits.</summary>
    public void ShowArea()
    {
        zoom = 1;
        pan = Vector2.Zero;
        ViewChanged();
    }

    /// <summary>Shows the whole region.</summary>
    public void ShowRegion()
    {
        zoom = RegionZoom;
        CentreOn(region.GetCenter());
    }

    /// <summary>Puts a point in the middle, or as near to it as the region's edge allows.</summary>
    /// <param name="metres">The point, in metres.</param>
    public void CentreOn(Vector2 metres)
    {
        pan = (bounds.GetCenter() - metres) * PixelsPerMetre;
        ViewChanged();
    }

    /// <summary>Zooms in or out round the middle of the view.</summary>
    /// <param name="times">How many times larger.</param>
    public void Magnify(float times) => Zoom(times, Size / 2);

    /// <summary>Takes the day's latest view and redraws.</summary>
    /// <param name="latest">The view.</param>
    public void Show(PlanView latest)
    {
        view = latest;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } wheel:
                Zoom(1.2f, wheel.Position);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } wheel:
                Zoom(1 / 1.2f, wheel.Position);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle } button:
                dragging = button.Pressed;
                break;
            case InputEventMouseMotion motion when dragging:
                pan += motion.Relative;
                ViewChanged();
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        DrawAreas();
        DrawRoads();
        DrawSelectedTrip();
        DrawSites();
        if (view.Phase != DayPhase.Plan)
        {
            DrawVans();
        }
    }

    private float AreaScale => Math.Min(Size.X / bounds.Size.X, Size.Y / bounds.Size.Y);

    private float RegionZoom => Math.Min(Size.X / region.Size.X, Size.Y / region.Size.Y) / AreaScale;

    private float PixelsPerMetre => AreaScale * zoom;

    private MapView View => new(PixelsPerMetre, (Size / 2) + pan - (bounds.GetCenter() * PixelsPerMetre));

    private Vector2 ToScreen(double x, double y) => ToScreen(new Vector2((float)x, (float)y));

    private Vector2 ToScreen(Vector2 p) => View.ToScreen(p);

    private Vector2 NodeAt(int node)
    {
        var p = map.NodePosition(node);
        return ToScreen(p.X, p.Y);
    }

    private void Zoom(float factor, Vector2 at)
    {
        var before = zoom;
        zoom = Math.Clamp(zoom * factor, RegionZoom, ClosestZoom);
        var applied = zoom / before;
        pan = ((pan + (Size / 2) - at) * applied) + at - (Size / 2);
        ViewChanged();
    }

    private void OnResized()
    {
        if (backdrop.Whole)
        {
            ShowRegion();
        }
        else
        {
            ViewChanged();
        }
    }

    // Keeps the view inside the region, and moves everything that depends on it.
    private void ViewChanged()
    {
        if (Size.X < 1 || Size.Y < 1)
        {
            return;
        }

        var half = Size / PixelsPerMetre / 2;
        var middle = bounds.GetCenter() - (pan / PixelsPerMetre);
        middle = new Vector2(Inside(middle.X, region.Position.X, region.End.X, half.X), Inside(middle.Y, region.Position.Y, region.End.Y, half.Y));
        pan = (bounds.GetCenter() - middle) * PixelsPerMetre;
        var whole = zoom <= RegionZoom * 1.02f;
        backdrop.Whole = whole;
        backdrop.AreaScale = AreaScale;
        backdrop.Show(View);
        miniMap.Visible = !whole;
        miniMap.Show(new Rect2(middle - half, half * 2));
        areaButton.SetPressedNoSignal(Math.Abs(zoom - 1) < 0.01f && pan.Length() < 1);
        regionButton.SetPressedNoSignal(whole);
        QueueRedraw();
    }

    private static float Inside(float at, float from, float to, float half) =>
        to - from <= half * 2 ? (from + to) / 2 : Math.Clamp(at, from + half, to - half);

    private void DrawAreas()
    {
        foreach (var area in map.File.Areas.OrderBy(a => a.Kind == AreaKind.Water ? 1 : 0))
        {
            var points = area.Polygon.Select(p => ToScreen(p.X, p.Y)).ToArray();
            if (points.Length >= 3)
            {
                DrawColoredPolygon(points, AreaColour(area.Kind));
            }
        }
    }

    private void DrawRoads()
    {
        var running = view.Phase is DayPhase.Running or DayPhase.Review;
        var lines = centreLines.Select(View.ToScreen).ToArray();
        for (var pass = 0; pass < 2; pass++)
        {
            for (var s = 0; s < centreLines.Length; s++)
            {
                var segment = map.Segment(s);
                var width = RoadPixels(segment);
                if (pass == 0)
                {
                    DrawPolyline(lines[s], Palette.RoadCasing, width + Math.Min(2, width * 0.7f), true);
                    continue;
                }

                var colour = RoadColour(segment.RoadType);
                if (running && s < frames.Segments.Length)
                {
                    colour = frames.Segments[s].Congestion switch
                    {
                        >= 3 => Palette.Bad,
                        2 => Palette.Warn,
                        _ => colour,
                    };
                }

                DrawPolyline(lines[s], colour, width, true);
            }
        }
    }

    private void DrawSelectedTrip()
    {
        var trip = view.Trips.FirstOrDefault(t => t.Id == SelectedTrip);
        if (trip is null || trip.Stops.Count == 0)
        {
            return;
        }

        var nodes = new List<int> { view.DepotNode };
        nodes.AddRange(trip.Stops.Select(s => view.Stores.First(store => store.Id == s.Store).Node));
        nodes.Add(view.DepotNode);
        for (var i = 1; i < nodes.Count; i++)
        {
            DrawDashedLine(NodeAt(nodes[i - 1]), NodeAt(nodes[i]), Palette.Green, 3, 10, true, true);
        }

        var font = PlanningTheme.Heading;
        for (var i = 0; i < trip.Stops.Count; i++)
        {
            var at = NodeAt(view.Stores.First(store => store.Id == trip.Stops[i].Store).Node) + new Vector2(-24, -22);
            DrawCircle(at, 13, Palette.Green);
            DrawString(font, at + new Vector2(-13, 6), UiText.Number(i + 1), HorizontalAlignment.Center, 26, 16, Colors.White);
        }
    }

    private void DrawSites()
    {
        var depot = NodeAt(view.DepotNode);
        var radius = SiteRadius * View.MarkSize;
        DrawRect(new Rect2(depot - new Vector2(radius, radius), new Vector2(radius * 2, radius * 2)), Palette.Ink);
        if (View.Detailed)
        {
            Label(depot + new Vector2(0, 30), view.DepotName, Palette.Ink);
        }

        foreach (var store in view.Stores)
        {
            var at = NodeAt(store.Node);
            DrawCircle(at, radius + 2, Colors.White);
            DrawCircle(at, radius, Palette.Orange);
            if (View.Detailed)
            {
                Label(at + new Vector2(0, 30), store.Name, Palette.Green);
            }
        }
    }

    private void DrawVans()
    {
        var labels = new HashSet<string>(StringComparer.Ordinal);
        for (var v = 0; v < frames.Vehicles.Length; v++)
        {
            var info = frames.VehicleInfos[v];
            var trip = view.Trips.Where(t => t.Vehicle == info.Id && t.Status is not (TripStatus.Planned or TripStatus.Back)).FirstOrDefault()
                ?? view.Trips.LastOrDefault(t => t.Vehicle == info.Id);
            var frame = frames.Vehicles[v];
            Vector2 at;
            if (frame.OnMap)
            {
                var pose = map.PoseAt(frame.Segment, frame.Fraction);
                at = ToScreen(pose.Position.X, pose.Position.Y);
            }
            else
            {
                at = NodeAt(view.DepotNode) + new Vector2(22 + (v * 18), -18);
            }

            DrawCircle(at, VanRadius + 2, Colors.White);
            DrawCircle(at, VanRadius, frame.Motion is VehicleMotion.Queuing ? Palette.Bad : frame.Motion is VehicleMotion.Slowing ? Palette.Warn : Palette.Green);
            if (trip is null || view.Phase == DayPhase.Plan)
            {
                continue;
            }

            var label = text.T(
                UiTextKeys.MapVan,
                ("vehicle", info.Name),
                ("driver", trip.DriverName),
                ("status", text.T(UiTextKeys.StatusKey(trip.Status))));
            if (labels.Add(label))
            {
                Label(at + new Vector2(0, -16), label, Palette.Ink);
            }
        }
    }

    // Text centred on a point, on a white halo so it reads over the roads.
    private void Label(Vector2 at, string label, Color colour)
    {
        var font = PlanningTheme.Text;
        const int size = 15;
        var width = font.GetStringSize(label, HorizontalAlignment.Left, -1, size).X;
        MapText.Draw(this, font, size, at - new Vector2(width / 2, 0), label, colour);
    }

    // Roads keep their width when the view zooms in, so they stay easy to follow, and get thinner on the whole region.
    // The streets inside a neighbourhood or an old town don't: from far off they are as thin as they really are, or a
    // town would be one white patch.
    private float RoadPixels(MapSegment segment)
    {
        var width = segment.RoadType switch
        {
            RoadType.Motorway => 6,
            RoadType.MainRoad => 4.5f,
            RoadType.CityStreet => 3,
            _ => 2,
        };
        var local = segment.RoadType == RoadType.OldTown || segment.SpeedLimit is > 0 and <= LocalSpeed;
        return local ? Math.Min(width, LocalMetres * PixelsPerMetre) : width * View.MarkSize;
    }

    internal static Color RoadColour(RoadType type) => type switch
    {
        RoadType.Motorway => Palette.Motorway,
        RoadType.MainRoad => Palette.MainRoad,
        _ => Palette.Street,
    };

    internal static Color AreaColour(AreaKind kind) => kind switch
    {
        AreaKind.Water => Palette.Water,
        AreaKind.Park or AreaKind.Rural or AreaKind.Dunes => Palette.Park,
        AreaKind.BusinessPark or AreaKind.Yard or AreaKind.CarPark => Palette.BusinessPark,
        _ => Palette.Town,
    };
}
