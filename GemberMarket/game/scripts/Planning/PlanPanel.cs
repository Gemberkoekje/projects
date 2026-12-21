using System.Globalization;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;
using GemberMarket.Core.Projections;
using GemberMarket.Core.Text;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The side panel (S3). While planning: what stops the day from starting, the trips, the selected trip's driver,
/// departure, stops and loads, and the depot. While the day runs and in review: where each trip is, the depot, and the
/// day's log. It sends commands and shows the session's answer; it keeps no state of its own beyond the selection.
/// </summary>
public partial class PlanPanel : ScrollContainer
{
    private const int LineNameWidth = 200;
    private const int SpinWidth = 120;
    private const int LogLines = 80;
    private static readonly int[] DepartureSteps = [-15, -5, 5, 15];
    private readonly UiText text;
    private readonly EventLines lines;
    private readonly VBoxContainer content = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private string newTripVehicle = "";
    private string newTripDriver = "";

    /// <summary>An empty panel.</summary>
    /// <param name="texts">The view's texts.</param>
    /// <param name="eventLines">How the log words events.</param>
    public PlanPanel(UiText texts, EventLines eventLines)
    {
        text = texts;
        lines = eventLines;
        HorizontalScrollMode = ScrollMode.Disabled;
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
        {
            margin.AddThemeConstantOverride(side, 18);
        }

        margin.AddChild(content);
        AddChild(margin);
    }

    /// <summary>Raised with commands for the session, to run in order.</summary>
    public event Action<IReadOnlyList<GameCommand>> CommandsSent = _ => { };

    /// <summary>Raised with a trip's id when the player selects it.</summary>
    public event Action<string> TripSelected = _ => { };

    /// <summary>Rebuilds the panel for a view of the day.</summary>
    /// <param name="view">The view.</param>
    /// <param name="selectedTrip">The selected trip's id, or empty.</param>
    /// <param name="today">The day's events so far.</param>
    public void ShowDay(PlanView view, string selectedTrip, IReadOnlyList<GameEvent> today)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(today);
        var scroll = ScrollVertical;
        foreach (var child in content.GetChildren())
        {
            content.RemoveChild(child);
            child.QueueFree();
        }

        if (view.Phase == DayPhase.Plan)
        {
            AddProblems(view);
            AddTrips(view, selectedTrip);
            var trip = view.Trips.FirstOrDefault(t => t.Id == selectedTrip);
            if (trip is not null)
            {
                AddTripEditor(view, trip);
            }
        }
        else
        {
            AddRunningTrips(view);
        }

        if (view.Phase is DayPhase.Plan or DayPhase.Running)
        {
            AddDepot(view, today);
        }

        if (view.Phase != DayPhase.Plan)
        {
            AddLog(today);
        }

        SetDeferred(ScrollContainer.PropertyName.ScrollVertical, scroll);
    }

    // Deferred, so the panel isn't rebuilt while the control that sent the command is still handling its input.
    private void Send(params GameCommand[] commands) => Callable.From(() => CommandsSent(commands)).CallDeferred();

    private void AddProblems(PlanView view)
    {
        content.AddChild(PlanningTheme.HeadingLabel(text.T(UiTextKeys.ProblemsHeading)));
        if (view.Problems.Count == 0)
        {
            content.AddChild(PlanningTheme.TextLabel(text.T(UiTextKeys.ProblemsNone), Palette.GoodText));
        }

        foreach (var problem in view.Problems)
        {
            content.AddChild(PlanningTheme.TextLabel(problem.Text, Palette.BadText));
        }

        content.AddChild(new HSeparator());
    }

    private void AddTrips(PlanView view, string selectedTrip)
    {
        content.AddChild(PlanningTheme.HeadingLabel(text.T(UiTextKeys.TripsHeading)));
        if (view.Trips.Count == 0)
        {
            content.AddChild(PlanningTheme.TextLabel(text.T(UiTextKeys.TripsNone), Palette.Muted));
        }

        var row = new HFlowContainer();
        foreach (var trip in view.Trips)
        {
            var id = trip.Id;
            var button = PlanningTheme.ActionButton(text.T(UiTextKeys.TripTitle, ("trip", trip.Id), ("vehicle", trip.VehicleName), ("driver", trip.DriverName)), () => TripSelected(id));
            button.ToggleMode = true;
            button.ButtonPressed = trip.Id == selectedTrip;
            row.AddChild(button);
        }

        content.AddChild(row);
        if (!view.Vehicles.Any(v => v.Id == newTripVehicle))
        {
            newTripVehicle = view.Vehicles.Count > 0 ? view.Vehicles[0].Id : "";
        }

        if (!view.Drivers.Any(d => d.Id == newTripDriver))
        {
            newTripDriver = view.Drivers.Count > 0 ? view.Drivers[0].Id : "";
        }

        var create = new HBoxContainer();
        create.AddChild(Choice(view.Vehicles.Select(v => (v.Id, v.Name)), newTripVehicle, id => newTripVehicle = id));
        create.AddChild(Choice(view.Drivers.Select(d => (d.Id, d.Name)), newTripDriver, id => newTripDriver = id));
        create.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.TripsNew), () => Send(new CreateTrip
        {
            Vehicle = newTripVehicle,
            Driver = newTripDriver,
            Depart = DefaultDeparture(view),
        })));
        content.AddChild(create);
        content.AddChild(new HSeparator());
    }

    private void AddTripEditor(PlanView view, TripView trip)
    {
        var id = trip.Id;
        content.AddChild(PlanningTheme.HeadingLabel(text.T(UiTextKeys.TripTitle, ("trip", trip.Id), ("vehicle", trip.VehicleName), ("driver", trip.DriverName))));
        var summary = trip.Estimated
            ? text.T(
                UiTextKeys.TripSummary,
                ("load", UiText.Clock(trip.LoadStart)),
                ("depart", UiText.Clock(trip.Depart)),
                ("back", UiText.Clock(trip.Return)),
                ("km", trip.Km.ToString("0.0", CultureInfo.InvariantCulture)),
                ("cages", UiText.Number(trip.Cages)),
                ("capacity", UiText.Number(trip.CageCapacity)))
            : text.T(UiTextKeys.TripNoEstimate, ("depart", UiText.Clock(trip.Depart)), ("cages", UiText.Number(trip.Cages)), ("capacity", UiText.Number(trip.CageCapacity)));
        content.AddChild(PlanningTheme.TextLabel(summary, trip.Cages > trip.CageCapacity ? Palette.BadText : Palette.Muted));

        var driver = new HBoxContainer();
        driver.AddChild(Fixed(PlanningTheme.TextLabel(text.T(UiTextKeys.TripDriver), Palette.Ink)));
        driver.AddChild(Choice(view.Drivers.Select(d => (d.Id, d.Name)), trip.Driver, chosen => Send(new AssignDriver { Trip = id, Driver = chosen })));
        content.AddChild(driver);

        var depart = new HBoxContainer();
        depart.AddChild(Fixed(PlanningTheme.TextLabel(text.T(UiTextKeys.TripDepart), Palette.Ink)));
        var time = new LineEdit { Text = UiText.Clock(trip.Depart), CustomMinimumSize = new Vector2(96, PlanningTheme.ControlHeight) };
        time.TextSubmitted += typed =>
        {
            if (ClockTime.TryParse(typed.Trim(), out var at))
            {
                Send(new SetDeparture { Trip = id, Depart = at });
            }
        };
        depart.AddChild(time);
        foreach (var step in DepartureSteps)
        {
            var label = step < 0 ? $"−{-step}" : $"+{step}";
            var to = GameTime.TimeOfDay(trip.Depart) + (step * 60);
            depart.AddChild(PlanningTheme.ActionButton(label, () => Send(new SetDeparture { Trip = id, Depart = new ClockTime(Math.Max(0, to)) })));
        }

        content.AddChild(depart);
        content.AddChild(PlanningTheme.HeadingLabel(text.T(UiTextKeys.StopsHeading)));
        for (var i = 0; i < trip.Stops.Count; i++)
        {
            AddStop(view, trip, i);
        }

        var add = new HBoxContainer();
        var candidates = StoresForNewStop(view, trip);
        var storeChoice = candidates.Count > 0 ? candidates[0].Id : "";
        add.AddChild(Choice(candidates.Select(s => (s.Id, s.Name)), storeChoice, chosen => storeChoice = chosen));
        add.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.StopAdd), () => Send(new AddStop { Trip = id, Store = storeChoice, Index = trip.Stops.Count })));
        content.AddChild(add);
        content.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.TripDelete), () => Send(new DeleteTrip { Trip = id })));
        content.AddChild(new HSeparator());
    }

    private void AddStop(PlanView view, TripView trip, int index)
    {
        var id = trip.Id;
        var stop = trip.Stops[index];
        var store = view.Stores.First(s => s.Id == stop.Store);
        var box = new VBoxContainer();
        var title = new HBoxContainer();
        var name = PlanningTheme.TextLabel(text.T(UiTextKeys.StopTitle, ("index", UiText.Number(index + 1)), ("store", stop.StoreName)), Palette.Ink);
        name.AddThemeFontOverride("font", PlanningTheme.Heading);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddChild(name);
        title.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.StopUp), () => Send(new MoveStop { Trip = id, From = index, To = Math.Max(0, index - 1) })));
        title.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.StopDown), () => Send(new MoveStop { Trip = id, From = index, To = Math.Min(trip.Stops.Count - 1, index + 1) })));
        title.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.StopRemove), () => Send(new RemoveStop { Trip = id, Index = index })));
        box.AddChild(title);

        string times;
        Color colour;
        if (stop.Arrival < 0)
        {
            (times, colour) = (text.T(UiTextKeys.StopNoEstimate), Palette.Muted);
        }
        else if (stop.AfterSlot || !stop.HasSlot)
        {
            (times, colour) = (text.T(UiTextKeys.StopAfterSlot, ("arrival", UiText.Clock(stop.Arrival))), Palette.BadText);
        }
        else
        {
            var waits = GameTime.TimeOfDay(stop.Arrival) < stop.Slot.Start.Seconds;
            times = text.T(UiTextKeys.StopTimes, ("arrival", UiText.Clock(stop.Arrival)), ("slot", stop.Slot.ToString()), ("done", UiText.Clock(stop.Done)));
            colour = waits ? Palette.Ink : Palette.GoodText;
        }

        box.AddChild(PlanningTheme.TextLabel(times, colour));
        foreach (var line in store.Lines)
        {
            var lineId = line.Line;
            var row = new HBoxContainer();
            row.AddChild(Fixed(PlanningTheme.TextLabel(line.LineName, Palette.Ink)));
            var cases = new SpinBox
            {
                MinValue = 0,
                MaxValue = 999,
                Step = 1,
                Rounded = true,
                CustomMinimumSize = new Vector2(SpinWidth, PlanningTheme.ControlHeight),
            };
            cases.SetValueNoSignal(stop.Loads.FirstOrDefault(l => l.Line == lineId)?.Cases ?? 0);
            cases.ValueChanged += value => Send(new SetLoad { Trip = id, Stop = index, Line = lineId, Cases = (int)value });
            row.AddChild(cases);
            var info = PlanningTheme.TextLabel(
                text.T(UiTextKeys.LoadInfo, ("due", UiText.Number(line.DueToday)), ("tomorrow", UiText.Number(line.DueTomorrow)), ("stock", UiText.Number(line.Stock))),
                Palette.Muted);
            info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(info);
            box.AddChild(row);
        }

        box.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.StopFill), () => Send(
            store.Lines.Where(l => l.DueToday > 0)
                .Select(l => (GameCommand)new SetLoad { Trip = id, Stop = index, Line = l.Line, Cases = l.DueToday })
                .ToArray())));
        content.AddChild(box);
    }

    private void AddRunningTrips(PlanView view)
    {
        content.AddChild(PlanningTheme.HeadingLabel(text.T(UiTextKeys.TripsHeading)));
        foreach (var trip in view.Trips)
        {
            content.AddChild(PlanningTheme.TextLabel(
                text.T(UiTextKeys.TripRunning, ("trip", trip.Id), ("vehicle", trip.VehicleName), ("driver", trip.DriverName), ("status", text.T(UiTextKeys.StatusKey(trip.Status)))),
                Palette.Ink));
            for (var i = 0; i < trip.Stops.Count; i++)
            {
                var stop = trip.Stops[i];
                var here = stop.State == StopState.Pending && stop.Arrived >= 0;
                var key = here ? UiTextKeys.StopHere : UiTextKeys.StopStateKey(stop.State);
                var line = text.T(
                    key,
                    ("index", UiText.Number(i + 1)),
                    ("store", stop.StoreName),
                    ("arrival", UiText.Clock(stop.Arrived >= 0 ? stop.Arrived : stop.Arrival)),
                    ("done", UiText.Clock(stop.UnloadEnd >= 0 ? stop.UnloadEnd : stop.Done)));
                var colour = stop.State switch
                {
                    StopState.Delivered => Palette.GoodText,
                    StopState.Refused => Palette.BadText,
                    _ => Palette.Muted,
                };
                content.AddChild(PlanningTheme.TextLabel(line, colour));
            }
        }

        content.AddChild(new HSeparator());
    }

    private void AddDepot(PlanView view, IReadOnlyList<GameEvent> today)
    {
        content.AddChild(PlanningTheme.HeadingLabel(text.T(UiTextKeys.DepotHeading)));
        foreach (var line in view.Depot)
        {
            var lineId = line.Line;
            content.AddChild(PlanningTheme.TextLabel(
                text.T(UiTextKeys.DepotLine, ("line", line.Name), ("stock", UiText.Number(line.Stock)), ("planned", UiText.Number(line.Planned)), ("perCage", UiText.Number(line.CasesPerCage))),
                line.Planned > line.Stock ? Palette.BadText : Palette.Ink));
            var row = new HBoxContainer();
            var cases = new SpinBox
            {
                MinValue = 1,
                MaxValue = 999,
                Step = 1,
                Rounded = true,
                CustomMinimumSize = new Vector2(SpinWidth, PlanningTheme.ControlHeight),
            };
            cases.SetValueNoSignal(Math.Max(1, line.Planned));
            row.AddChild(cases);
            row.AddChild(PlanningTheme.ActionButton(text.T(UiTextKeys.DepotOrder), () => Send(new OrderDepotStock { Line = lineId, Cases = (int)cases.Value })));
            content.AddChild(row);
        }

        foreach (var order in today.Where(e => e.Kind == EventKind.DepotStockOrdered))
        {
            var name = view.Depot.FirstOrDefault(d => d.Line == order.Line)?.Name ?? order.Line;
            content.AddChild(PlanningTheme.TextLabel(
                text.T(UiTextKeys.DepotOrdered, ("cases", UiText.Number(order.Cases)), ("line", name), ("time", order.Text)),
                Palette.Muted));
        }

        content.AddChild(new HSeparator());
    }

    private void AddLog(IReadOnlyList<GameEvent> today)
    {
        content.AddChild(PlanningTheme.HeadingLabel(text.T(UiTextKeys.LogHeading)));
        foreach (var e in today.Where(lines.Shows).Reverse().Take(LogLines))
        {
            var colour = e.Kind is EventKind.SlotMissed or EventKind.DeliveryRefused or EventKind.ShortDelivered or EventKind.ShelfEmptied or EventKind.BatchSpoiled or EventKind.StockThrownOut
                ? Palette.BadText
                : e.Kind is EventKind.BroadcastAired or EventKind.DriverCalledIn or EventKind.IncidentReported or EventKind.Rerouted or EventKind.DriverStuck
                    ? Palette.Green
                    : Palette.Ink;
            content.AddChild(PlanningTheme.TextLabel(lines.Line(e), colour));
        }
    }

    // The stores to offer for a new stop (S3.1): first those on no trip today, then those on another trip, last those
    // already on this one, each group in the scenario's order. The first is chosen, so adding stops one after another
    // takes the stores in turn.
    private static List<StoreView> StoresForNewStop(PlanView view, TripView trip) =>
        view.Stores
            .OrderBy(store => trip.Stops.Any(s => s.Store == store.Id) ? 2 : view.Trips.Any(t => t.Stops.Any(s => s.Store == store.Id)) ? 1 : 0)
            .ToList();

    // Leaving as the earliest slot of the scenario's stores opens, but not before the plan time.
    private static ClockTime DefaultDeparture(PlanView view)
    {
        var plan = GameTime.TimeOfDay(view.PlanTime);
        var first = view.Stores.SelectMany(s => s.Slots).Select(s => s.Start.Seconds).DefaultIfEmpty(plan).Min();
        return new ClockTime(Math.Max(plan, first));
    }

    private static Control Fixed(Label label)
    {
        label.CustomMinimumSize = new Vector2(LineNameWidth, 0);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        return label;
    }

    // A drop-down of (id, name) pairs; calls back with the chosen id.
    private static OptionButton Choice(IEnumerable<(string Id, string Name)> items, string selected, Action<string> chosen)
    {
        var button = new OptionButton { CustomMinimumSize = new Vector2(0, PlanningTheme.ControlHeight) };
        var ids = new List<string>();
        foreach (var (id, name) in items)
        {
            button.AddItem(name);
            ids.Add(id);
        }

        button.Select(Math.Max(0, ids.IndexOf(selected)));
        button.ItemSelected += index => chosen(ids[(int)index]);
        return button;
    }
}
