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
/// </summary>
public partial class PlanMap : Control
{
    private const float VanRadius = 8;
    private const float SiteRadius = 9;
    private const int LocalSpeed = 30;
    private const float LocalMetres = 9;
    private readonly RoadMap map;
    private readonly UiText text;
    private readonly FrameBuffer frames;
    private readonly Vector2[][] centreLines;
    private readonly Rect2 bounds;
    private PlanView view;
    private float zoom = 1;
    private Vector2 pan;
    private bool dragging;

    /// <summary>A map of the region.</summary>
    /// <param name="roadMap">The region.</param>
    /// <param name="texts">The view's texts.</param>
    /// <param name="buffer">The frame buffer the vans are drawn from.</param>
    /// <param name="first">The day's first view.</param>
    public PlanMap(RoadMap roadMap, UiText texts, FrameBuffer buffer, PlanView first)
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

        var all = map.File.Nodes.Select(n => new Vector2((float)n.X, (float)n.Y)).ToList();
        var min = new Vector2(all.Min(p => p.X), all.Min(p => p.Y));
        var max = new Vector2(all.Max(p => p.X), all.Max(p => p.Y));
        bounds = new Rect2(min, max - min).Grow(150);
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
    }

    /// <summary>The trip whose stops are drawn, or empty.</summary>
    public string SelectedTrip { get; set; } = "";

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
                QueueRedraw();
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Palette.Paper);
        DrawAreas();
        DrawRoads();
        DrawSelectedTrip();
        DrawSites();
        if (view.Phase != DayPhase.Plan)
        {
            DrawVans();
        }
    }

    private float PixelsPerMetre => Math.Min(Size.X / bounds.Size.X, Size.Y / bounds.Size.Y) * zoom;

    private Vector2 ToScreen(double x, double y) =>
        ((new Vector2((float)x, (float)y) - bounds.GetCenter()) * PixelsPerMetre) + (Size / 2) + pan;

    private Vector2 ToScreen(Vector2 p) => ToScreen(p.X, p.Y);

    private Vector2 NodeAt(int node)
    {
        var p = map.NodePosition(node);
        return ToScreen(p.X, p.Y);
    }

    private void Zoom(float factor, Vector2 at)
    {
        var before = zoom;
        zoom = Math.Clamp(zoom * factor, 0.5f, 12f);
        var applied = zoom / before;
        pan = ((pan + (Size / 2) - at) * applied) + at - (Size / 2);
        QueueRedraw();
    }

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
        for (var pass = 0; pass < 2; pass++)
        {
            for (var s = 0; s < centreLines.Length; s++)
            {
                var segment = map.Segment(s);
                var width = RoadPixels(segment);
                var points = centreLines[s].Select(ToScreen).ToArray();
                if (pass == 0)
                {
                    DrawPolyline(points, Palette.RoadCasing, width + Math.Min(2, width * 0.7f), true);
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

                DrawPolyline(points, colour, width, true);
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
        DrawRect(new Rect2(depot - new Vector2(SiteRadius, SiteRadius), new Vector2(SiteRadius * 2, SiteRadius * 2)), Palette.Ink);
        Label(depot + new Vector2(0, 30), view.DepotName, Palette.Ink);
        foreach (var store in view.Stores)
        {
            var at = NodeAt(store.Node);
            DrawCircle(at, SiteRadius + 2, Colors.White);
            DrawCircle(at, SiteRadius, Palette.Orange);
            Label(at + new Vector2(0, 30), store.Name, Palette.Green);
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
        var left = at - new Vector2(width / 2, 0);
        DrawStringOutline(font, left, label, HorizontalAlignment.Left, -1, size, 5, new Color(1, 1, 1, 0.9f));
        DrawString(font, left, label, HorizontalAlignment.Left, -1, size, colour);
    }

    // Roads keep their width at every zoom, so they stay easy to follow. The streets inside a neighbourhood or an old
    // town don't: from far off they are as thin as they really are, or a town would be one white patch.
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
        return local ? Math.Min(width, LocalMetres * PixelsPerMetre) : width;
    }

    private static Color RoadColour(RoadType type) => type switch
    {
        RoadType.Motorway => Palette.Motorway,
        RoadType.MainRoad => Palette.MainRoad,
        _ => Palette.Street,
    };

    private static Color AreaColour(AreaKind kind) => kind switch
    {
        AreaKind.Water => Palette.Water,
        AreaKind.Park or AreaKind.Rural => Palette.Park,
        _ => Palette.Town,
    };
}
