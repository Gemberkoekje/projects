using GemberMarket.Core.Commands;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Projections;
using GemberMarket.Core.Stores;

namespace GemberMarket.Core.Game;

/// <summary>Read-only views for the planning screen (BUILD_BRIEF §8.1). Taking one changes nothing.</summary>
public sealed partial class GameSession
{
    /// <summary>The weekday of the current day.</summary>
    public Weekday Weekday => (Weekday)((((int)Scenario.StartsOn - 1 + Day) % 7) + 1);

    /// <summary>
    /// Today as the planning screen shows it. In the plan phase each trip is timed by the same estimate StartDay
    /// commits, and <see cref="PlanView.Problems"/> lists everything StartDay would refuse.
    /// </summary>
    /// <returns>A snapshot of the day.</returns>
    public PlanView ViewPlan()
    {
        var problems = new List<Rejection>();
        var estimates = Phase == DayPhase.Plan ? CheckPlan(problems) : [];
        return new PlanView
        {
            Day = Day,
            Weekday = Weekday,
            Phase = Phase,
            Now = Now,
            PlanTime = PlanTime(Day),
            DayEnd = DayEndTime,
            Trips = TodaysTrips().OrderBy(t => t.Index).Select(t => ViewTrip(t, estimates.Find(e => e.Trip == t) ?? new TripEstimate(t, 0))).ToArray(),
            Problems = problems,
            Stores = stores.Select(ViewStore).ToArray(),
            Vehicles = vehicles.Select(v => new VehicleView(v.Entry.Id, v.Entry.Name, v.Type.Id, v.Type.Cages, v.Type.Temperature)).ToArray(),
            Drivers = drivers.Select(d => new DriverView(d.Entry.Id, d.Entry.Name, d.Fatigue)).ToArray(),
            DepotNode = depotNode,
            DepotName = depotName,
            Depot = lines.Select((l, i) => new DepotLineView(l.Id, l.Name, Batch.Total(depot[i]), PlannedLine(i), l.CasesPerCage, l.LeadDays)).ToArray(),
        };
    }

    // A trip timed by its estimate in the plan phase, by the committed plan after. A trip the planner can't time (no
    // stops, or no route) comes with an estimate for no stops.
    private TripView ViewTrip(Trip trip, TripEstimate estimate)
    {
        var planning = Phase == DayPhase.Plan;
        var estimated = !planning || estimate.Arrival.Length == trip.Stops.Count && estimate.NoRoute < 0 && trip.Stops.Count > 0;
        var loadStart = !planning ? trip.PlannedLoadStart : estimated ? estimate.LoadStart : trip.Depart - LoadSeconds(trip);
        var back = !planning ? trip.PlannedReturn : estimated ? estimate.Return : trip.Depart;
        return new TripView
        {
            Id = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            VehicleName = trip.Vehicle.Entry.Name,
            Driver = trip.Driver.Entry.Id,
            DriverName = trip.Driver.Entry.Name,
            Depart = trip.Depart,
            Estimated = estimated,
            LoadStart = loadStart,
            Return = back,
            Km = !planning ? trip.PlannedKm : estimated ? estimate.Metres / 1000 : 0,
            Cages = PlannedCages(trip),
            CageCapacity = trip.Vehicle.Type.Cages,
            Status = trip.Status,
            LoadStarted = trip.LoadStart,
            Departed = trip.Departed,
            Returned = trip.Returned,
            Stops = trip.Stops.Select((stop, i) => ViewStop(stop, i, estimated ? estimate : new TripEstimate(trip, 0))).ToArray(),
        };
    }

    // A stop timed like its trip; −1 for the planned times when the trip has no estimate.
    private StopView ViewStop(TripStop stop, int index, TripEstimate estimate)
    {
        var planning = Phase == DayPhase.Plan;
        var known = !planning || index < estimate.Arrival.Length;
        var arrival = !planning ? stop.PlannedArrival : known ? estimate.Arrival[index] : -1;
        var hasSlot = TryNextSlot(stop.Store, known ? GameTime.TimeOfDay(arrival) : 0, out var slot) && known;
        return new StopView
        {
            Store = stop.Store.Entry.Id,
            StoreName = stop.Store.Name,
            Loads = stop.Loads.OrderBy(l => l.Line).Select(l => new LoadView(lines[l.Line].Id, lines[l.Line].Name, l.Cases)).ToArray(),
            Cages = StopCages(stop.Loads.Select(l => (l.Line, l.Cases))),
            Arrival = arrival,
            Done = !planning ? stop.PlannedDone : known ? estimate.Done[index] : -1,
            AfterSlot = !planning ? stop.PlannedAfterSlot : known && estimate.AfterSlot[index],
            HasSlot = hasSlot,
            Slot = slot,
            State = stop.State,
            Arrived = stop.Arrival,
            UnloadStart = stop.UnloadStart,
            UnloadEnd = stop.UnloadEnd,
        };
    }

    private StoreView ViewStore(StoreState store) => new()
    {
        Id = store.Entry.Id,
        Name = store.Name,
        Node = store.Node,
        Slots = store.Entry.Slots.OrderBy(s => s.Start.Seconds).ToArray(),
        Receiving = store.Entry.Receiving,
        Open = store.Entry.Open,
        Lines = store.Lines.Select((state, i) =>
            new StoreLineView(lines[i].Id, lines[i].Name, state.DueToday, state.DueTomorrow, state.Stock, PlannedFor(store, i))).ToArray(),
    };
}
