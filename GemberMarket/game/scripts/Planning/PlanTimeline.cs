using GemberMarket.Core.Game;
using GemberMarket.Core.Projections;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The timeline (S3): a lane per vehicle with each trip's loading, driving and stops as planned, the actual times
/// under them once the day runs, and a lane per store with its delivery slots and when the plan gets there.
/// Click a trip to select it.
/// </summary>
public partial class PlanTimeline : Control
{
    private const float LabelWidth = 190;
    private const float AxisHeight = 30;
    private const float VehicleLane = 58;
    private const float StoreLane = 36;
    private const float RightMargin = 18;
    private const int FontSize = 15;
    private PlanView view;
    private int axisEnd;

    /// <summary>A timeline of the day.</summary>
    /// <param name="first">The day's first view.</param>
    public PlanTimeline(PlanView first)
    {
        view = first;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(0, Height(first));
    }

    /// <summary>Raised with a trip's id when the player clicks it.</summary>
    public event Action<string> TripPicked = _ => { };

    /// <summary>The selected trip, drawn outlined.</summary>
    public string SelectedTrip { get; set; } = "";

    /// <summary>The time the "now" line is drawn at, in game seconds; fractional while the clock runs.</summary>
    public double Now { get; set; }

    /// <summary>Takes the day's latest view and redraws.</summary>
    /// <param name="latest">The view.</param>
    public void Show(PlanView latest)
    {
        view = latest;
        CustomMinimumSize = new Vector2(0, Height(latest));
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            return;
        }

        axisEnd = AxisEnd();
        for (var v = 0; v < view.Vehicles.Count; v++)
        {
            var top = AxisHeight + (v * VehicleLane);
            if (click.Position.Y < top || click.Position.Y >= top + VehicleLane)
            {
                continue;
            }

            var trip = view.Trips.FirstOrDefault(t => t.Vehicle == view.Vehicles[v].Id && X(t.LoadStart) - 4 <= click.Position.X && click.Position.X <= X(Math.Max(t.Return, t.Depart)) + 4);
            if (trip is not null)
            {
                TripPicked(trip.Id);
            }
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        axisEnd = AxisEnd();
        DrawRect(new Rect2(Vector2.Zero, Size), Palette.Panel);
        DrawAxis();
        for (var v = 0; v < view.Vehicles.Count; v++)
        {
            DrawVehicleLane(v, AxisHeight + (v * VehicleLane));
        }

        var storesTop = AxisHeight + (view.Vehicles.Count * VehicleLane);
        for (var s = 0; s < view.Stores.Count; s++)
        {
            DrawStoreLane(view.Stores[s], storesTop + (s * StoreLane));
        }

        if (view.Phase is DayPhase.Running or DayPhase.Review && Now <= axisEnd)
        {
            var x = X(Now);
            DrawLine(new Vector2(x, AxisHeight - 6), new Vector2(x, Size.Y), Palette.Ink, 2);
        }
    }

    private static float Height(PlanView view) => AxisHeight + (view.Vehicles.Count * VehicleLane) + (view.Stores.Count * StoreLane) + 8;

    // The axis runs from the plan time to an hour past the last slot, return or (while running) the clock, on the hour.
    private int AxisEnd()
    {
        var latest = view.Stores.SelectMany(s => s.Slots).Select(s => GameTime.At(view.Day, s.End)).DefaultIfEmpty(view.PlanTime)
            .Concat(view.Trips.Select(t => Math.Max(t.Return, t.Returned)))
            .Append(view.Phase == DayPhase.Running ? (int)Now : view.PlanTime)
            .Max();
        var end = ((latest + 3600 + 3599) / 3600) * 3600;
        return Math.Clamp(end, view.PlanTime + (6 * 3600), view.DayEnd);
    }

    private float X(double time)
    {
        var span = Math.Max(1, axisEnd - view.PlanTime);
        var width = Size.X - LabelWidth - RightMargin;
        return LabelWidth + (float)((time - view.PlanTime) / span * width);
    }

    private void DrawAxis()
    {
        var font = PlanningTheme.Text;
        for (var hour = view.PlanTime; hour <= axisEnd; hour += 3600)
        {
            var x = X(hour);
            DrawLine(new Vector2(x, AxisHeight - 4), new Vector2(x, Size.Y), Palette.Rule, 1);
            DrawString(font, new Vector2(x - 20, AxisHeight - 10), UiText.Clock(hour), HorizontalAlignment.Center, 40, FontSize - 2, Palette.Muted);
        }
    }

    private void DrawVehicleLane(int v, float top)
    {
        var vehicle = view.Vehicles[v];
        DrawLine(new Vector2(0, top), new Vector2(Size.X, top), Palette.Rule, 1);
        var trips = view.Trips.Where(t => t.Vehicle == vehicle.Id).ToList();
        var drivers = string.Join(", ", trips.Select(t => t.DriverName).Distinct());
        DrawString(PlanningTheme.Heading, new Vector2(12, top + 24), vehicle.Name, HorizontalAlignment.Left, LabelWidth - 16, FontSize + 1, Palette.Green);
        DrawString(PlanningTheme.Text, new Vector2(12, top + 46), drivers, HorizontalAlignment.Left, LabelWidth - 16, FontSize - 1, Palette.Muted);
        foreach (var trip in trips)
        {
            DrawPlanned(trip, top + 6, 22);
            if (trip.LoadStarted >= 0)
            {
                DrawActual(trip, top + 34, 14);
            }
        }
    }

    // The plan: loading, then on the road until it's back, with the stops on top: waiting for the slot, then unloading.
    private void DrawPlanned(TripView trip, float top, float height)
    {
        var end = Math.Max(trip.Return, trip.Depart);
        Bar(trip.LoadStart, trip.Depart, top, height, Palette.Rule);
        Bar(trip.Depart, end, top, height, new Color(Palette.Green, 0.28f));
        for (var i = 0; i < trip.Stops.Count; i++)
        {
            var stop = trip.Stops[i];
            if (stop.Arrival < 0)
            {
                continue;
            }

            if (stop.AfterSlot)
            {
                Bar(stop.Arrival - 300, stop.Arrival + 300, top, height, Palette.Bad);
                continue;
            }

            var unload = Math.Max(stop.Arrival, GameTime.At(view.Day, stop.Slot.Start));
            Bar(stop.Arrival, unload, top, height, new Color(Palette.Warn, 0.45f));
            Bar(unload, stop.Done, top, height, Palette.Orange);
            DrawString(PlanningTheme.Heading, new Vector2(X(unload), top + height - 5), UiText.Number(i + 1), HorizontalAlignment.Left, -1, FontSize - 2, Colors.White);
        }

        if (trip.Id == SelectedTrip)
        {
            DrawRect(new Rect2(X(trip.LoadStart) - 3, top - 3, X(end) - X(trip.LoadStart) + 6, height + 6), Palette.Green, false, 2);
        }
    }

    // What happened so far: loading, driving, waiting and unloading at each stop.
    private void DrawActual(TripView trip, float top, float height)
    {
        var now = Now;
        Bar(trip.LoadStarted, trip.Departed >= 0 ? trip.Departed : now, top, height, Palette.Muted);
        if (trip.Departed < 0)
        {
            return;
        }

        Bar(trip.Departed, trip.Returned >= 0 ? trip.Returned : now, top, height, Palette.Green);
        foreach (var stop in trip.Stops.Where(s => s.Arrived >= 0))
        {
            if (stop.State == StopState.Refused)
            {
                Bar(stop.Arrived, stop.Arrived + 300, top, height, Palette.Bad);
                continue;
            }

            Bar(stop.Arrived, stop.UnloadStart >= 0 ? stop.UnloadStart : now, top, height, Palette.Warn);
            if (stop.UnloadStart >= 0)
            {
                Bar(stop.UnloadStart, Math.Min(stop.UnloadEnd, now), top, height, Palette.Orange);
            }
        }
    }

    private void DrawStoreLane(StoreView store, float top)
    {
        DrawLine(new Vector2(0, top), new Vector2(Size.X, top), Palette.Rule, 1);
        DrawString(PlanningTheme.Text, new Vector2(12, top + 23), store.Name, HorizontalAlignment.Left, LabelWidth - 16, FontSize - 1, Palette.Ink);
        Bar(GameTime.At(view.Day, store.Open.Start), GameTime.At(view.Day, store.Open.End), top + 30, 3, Palette.Muted);
        foreach (var slot in store.Slots)
        {
            var left = X(GameTime.At(view.Day, slot.Start));
            var right = X(GameTime.At(view.Day, slot.End));
            DrawRect(new Rect2(left, top + 6, right - left, 20), new Color(Palette.Good, 0.18f));
            DrawRect(new Rect2(left, top + 6, right - left, 20), Palette.Good, false, 2);
        }

        foreach (var trip in view.Trips)
        {
            foreach (var stop in trip.Stops.Where(s => s.Store == store.Id))
            {
                if (stop.Arrival >= 0)
                {
                    var inSlot = stop.HasSlot && !stop.AfterSlot;
                    Marker(X(stop.Arrival), top + 16, inSlot ? Palette.Green : Palette.Bad, false);
                }

                if (stop.Arrived >= 0)
                {
                    Marker(X(stop.Arrived), top + 16, stop.State == StopState.Refused ? Palette.Bad : Palette.Ink, true);
                }
            }
        }
    }

    private void Bar(double from, double to, float top, float height, Color colour)
    {
        if (to <= from)
        {
            return;
        }

        var left = X(from);
        DrawRect(new Rect2(left, top, Math.Max(2, X(to) - left), height), colour);
    }

    // A planned arrival as an open diamond, an actual one filled.
    private void Marker(float x, float y, Color colour, bool filled)
    {
        Vector2[] points = [new(x, y - 9), new(x + 7, y), new(x, y + 9), new(x - 7, y)];
        if (filled)
        {
            DrawColoredPolygon(points, colour);
        }
        else
        {
            DrawPolyline([.. points, points[0]], colour, 2.5f, true);
        }
    }
}
