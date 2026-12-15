using System.Globalization;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Events;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Staff;
using GemberMarket.Core.Stores;

namespace GemberMarket.Core.Game;

/// <summary>Checking the day's plan at StartDay and starting the clock (BUILD_BRIEF §5.3, §6.7, §6.8).</summary>
public sealed partial class GameSession
{
    private bool[] incidentStartLogged = [];
    private bool[] incidentEndLogged = [];

    // Every reason the plan can't run, all at once; the estimates when it can.
    private List<TripEstimate> CheckPlan(List<Rejection> rejections)
    {
        var estimates = new List<TripEstimate>();
        var sinceBreak = new int[drivers.Length];
        var lastReturn = Enumerable.Repeat(-1, drivers.Length).ToArray();
        foreach (var trip in TodaysTrips().OrderBy(t => t.Depart).ThenBy(t => t.Index))
        {
            if (trip.Stops.Count == 0)
            {
                Reject(rejections, RejectReason.TripHasNoStops, ("trip", trip.Id));
                continue;
            }

            var driver = trip.Driver.Index;
            var estimate = Estimate(trip, lastReturn[driver], ref sinceBreak[driver]);
            lastReturn[driver] = estimate.Return;
            if (estimate.NoRoute >= 0)
            {
                var place = estimate.NoRoute < trip.Stops.Count ? trip.Stops[estimate.NoRoute].Store.Name : depotName;
                Reject(rejections, RejectReason.NoRoute, ("vehicle", trip.Vehicle.Entry.Name), ("store", place), ("time", GameTime.Clock(trip.Depart)));
                continue;
            }

            if (estimate.LoadStart < PlanTime(Day))
            {
                Reject(rejections, RejectReason.DepartureOutsideDay, ("time", Numbers.Clock.PlanTime.ToString()));
            }

            if (estimate.Return > DayEndTime)
            {
                Reject(rejections, RejectReason.ReturnsAfterDayEnd, ("trip", trip.Id), ("time", GameTime.Clock(estimate.Return)));
            }

            var cages = PlannedCages(trip);
            if (cages > trip.Vehicle.Type.Cages)
            {
                Reject(
                    rejections,
                    RejectReason.ExceedsCapacity,
                    ("vehicle", trip.Vehicle.Entry.Name),
                    ("cages", Number(trip.Vehicle.Type.Cages)),
                    ("trip", trip.Id),
                    ("needed", Number(cages)));
            }

            estimates.Add(estimate);
        }

        CheckDriving(estimates, rejections);
        CheckOverlaps(estimates, rejections);
        CheckRange(estimates, rejections);
        for (var line = 0; line < lines.Length; line++)
        {
            var depotCases = Batch.Total(depot[line]);
            if (PlannedLine(line) > depotCases)
            {
                Reject(rejections, RejectReason.DepotStockTooLow, ("cases", Number(depotCases)), ("line", lines[line].Name));
            }
        }

        return estimates;
    }

    // A trip as the planner expects it: the driver's choice of roads, timed with the control room's typical estimates,
    // waiting for slots, unloading, and a break wherever the driving since the last one would pass the limit.
    private TripEstimate Estimate(Trip trip, int lastReturn, ref int sinceBreak)
    {
        var estimate = new TripEstimate(trip, trip.Stops.Count) { LoadStart = trip.Depart - LoadSeconds(trip) };
        var breakAfter = (int)(Numbers.Staff.BreakAfterHours * 3600);
        var breakSeconds = Numbers.Staff.BreakMinutes * 60;
        if (lastReturn < 0 || estimate.LoadStart - lastReturn >= breakSeconds)
        {
            sinceBreak = 0;
        }

        var profile = DriverProfile.Create(Content.Map, Content.Traffic, trip.Driver.Entry, trip.Vehicle.Class);
        var time = trip.Depart;
        var node = depotNode;
        for (var i = 0; i <= trip.Stops.Count; i++)
        {
            var to = i < trip.Stops.Count ? trip.Stops[i].Store.Node : depotNode;
            if (!PlanLeg(profile, node, to, time, out var arrival, out var metres))
            {
                estimate.NoRoute = i;
                return estimate;
            }

            if (sinceBreak + (arrival - time) > breakAfter)
            {
                time += breakSeconds;
                sinceBreak = 0;
                if (!PlanLeg(profile, node, to, time, out arrival, out metres))
                {
                    estimate.NoRoute = i;
                    return estimate;
                }
            }

            sinceBreak += arrival - time;
            estimate.DrivingSeconds += arrival - time;
            estimate.Metres += metres;
            time = arrival;
            node = to;
            if (i == trip.Stops.Count)
            {
                break;
            }

            var stop = trip.Stops[i];
            estimate.Arrival[i] = time;
            if (!TryNextSlot(stop.Store, GameTime.TimeOfDay(time), out var slot))
            {
                estimate.AfterSlot[i] = true;
                estimate.Done[i] = time;
                continue;
            }

            if (slot.Start.Seconds > GameTime.TimeOfDay(time))
            {
                var opens = GameTime.At(Day, slot.Start);
                if (opens - time >= breakSeconds)
                {
                    sinceBreak = 0;
                }

                time = opens;
            }

            time += UnloadSeconds(trip.Driver, stop.Store, StopCages(stop.Loads.Select(l => (l.Line, l.Cases)))).Total;
            estimate.Done[i] = time;
        }

        estimate.Return = time;
        return estimate;
    }

    // The driver's route, timed with the control room's typical estimates (§6.3): what the planner's timeline shows.
    private bool PlanLeg(DriverProfile profile, int from, int to, int depart, out int arrival, out double metres)
    {
        arrival = depart;
        metres = 0;
        if (from == to)
        {
            return true;
        }

        if (!router.TryPlan(from, to, depart, PlanTime(Day), profile, scratchPlan))
        {
            return false;
        }

        var time = (double)depart;
        for (var i = 0; i < scratchPlan.Count; i++)
        {
            var segment = graph.Segment(scratchPlan.Arc(i));
            time += model.Estimate(segment, (int)Math.Round(time), PlanTime(Day), controlRoom).Typical;
            metres += Content.Map.SegmentLength(segment);
        }

        arrival = (int)Math.Round(time);
        return true;
    }

    private void CheckDriving(List<TripEstimate> estimates, List<Rejection> rejections)
    {
        var limit = Numbers.Staff.MaxDrivingHours * 3600;
        foreach (var driver in drivers)
        {
            var seconds = estimates.Where(e => e.Trip.Driver == driver).Sum(e => e.DrivingSeconds);
            if (seconds > limit)
            {
                Reject(
                    rejections,
                    RejectReason.ExceedsDrivingTime,
                    ("driver", driver.Entry.Name),
                    ("hours", (seconds / 3600.0).ToString("0.0", CultureInfo.InvariantCulture)),
                    ("limit", Numbers.Staff.MaxDrivingHours.ToString("0.#", CultureInfo.InvariantCulture)));
            }
        }
    }

    // A vehicle or driver can't load for a trip before their previous one is planned back.
    private void CheckOverlaps(List<TripEstimate> estimates, List<Rejection> rejections)
    {
        foreach (var vehicle in vehicles)
        {
            var own = estimates.Where(e => e.Trip.Vehicle == vehicle).OrderBy(e => e.LoadStart).ToList();
            for (var i = 1; i < own.Count; i++)
            {
                if (own[i].LoadStart < own[i - 1].Return)
                {
                    Reject(rejections, RejectReason.VehicleBusy, ("vehicle", vehicle.Entry.Name), ("trip", own[i - 1].Trip.Id));
                }
            }
        }

        foreach (var driver in drivers)
        {
            var own = estimates.Where(e => e.Trip.Driver == driver).OrderBy(e => e.LoadStart).ToList();
            for (var i = 1; i < own.Count; i++)
            {
                if (own[i].LoadStart < own[i - 1].Return)
                {
                    Reject(rejections, RejectReason.DriverBusy, ("driver", driver.Entry.Name), ("trip", own[i - 1].Trip.Id));
                }
            }
        }
    }

    // An electric trip longer than the charge can't be planned; charging between trips adds km per hour (§6.7).
    private void CheckRange(List<TripEstimate> estimates, List<Rejection> rejections)
    {
        foreach (var vehicle in vehicles.Where(v => v.Type.RangeKm > 0))
        {
            var charge = vehicle.ChargeKm;
            var since = PlanTime(Day);
            foreach (var estimate in estimates.Where(e => e.Trip.Vehicle == vehicle).OrderBy(e => e.LoadStart))
            {
                charge = Math.Min(vehicle.Type.RangeKm, charge + (Math.Max(0, estimate.LoadStart - since) / 3600.0 * Numbers.Operations.ChargeKmPerHour));
                var km = estimate.Metres / 1000;
                if (km > charge)
                {
                    Reject(
                        rejections,
                        RejectReason.ExceedsRange,
                        ("vehicle", vehicle.Entry.Name),
                        ("trip", estimate.Trip.Id),
                        ("km", km.ToString("0", CultureInfo.InvariantCulture)),
                        ("range", charge.ToString("0", CultureInfo.InvariantCulture)));
                }

                charge -= km;
                since = estimate.Return;
            }
        }
    }

    private void CommitPlan(List<TripEstimate> estimates)
    {
        Phase = DayPhase.Running;
        for (var line = 0; line < lines.Length; line++)
        {
            depotAtDayStart[line] = Batch.Total(depot[line]);
        }

        foreach (var estimate in estimates)
        {
            var trip = estimate.Trip;
            trip.PlannedLoadStart = estimate.LoadStart;
            trip.PlannedReturn = estimate.Return;
            trip.PlannedKm = estimate.Metres / 1000;
            for (var i = 0; i < trip.Stops.Count; i++)
            {
                trip.Stops[i].PlannedArrival = estimate.Arrival[i];
                trip.Stops[i].PlannedDone = estimate.Done[i];
                trip.Stops[i].PlannedAfterSlot = estimate.AfterSlot[i];
            }
        }

        Log(EventKind.PlanCommitted, e => e with { Text = $"{estimates.Count} trips" });
        ScheduleIncidents();
        ScheduleRadio();
        ScheduleStores();
        foreach (var estimate in estimates.OrderBy(e => e.Trip.Index))
        {
            Schedule(estimate.LoadStart, HappeningKind.TripLoad, estimate.Trip.Index);
        }
    }

    private void ScheduleIncidents()
    {
        if (incidentStartLogged.Length != incidents.Length)
        {
            incidentStartLogged = new bool[incidents.Length];
            incidentEndLogged = new bool[incidents.Length];
        }

        for (var i = 0; i < incidents.Length; i++)
        {
            var incident = incidents[i];
            if (!incidentStartLogged[i] && incident.Start <= DayEndTime)
            {
                incidentStartLogged[i] = true;
                if (incident.Start <= Now)
                {
                    Log(EventKind.IncidentStarted, e => e with { Incident = incident.Id, Text = incident.Road });
                }
                else
                {
                    Schedule(incident.Start, HappeningKind.IncidentStart, i);
                }
            }

            if (!incidentEndLogged[i] && incident.End <= DayEndTime)
            {
                incidentEndLogged[i] = true;
                if (incident.End <= Now)
                {
                    Log(EventKind.IncidentEnded, e => e with { Incident = incident.Id, Text = incident.Road });
                }
                else
                {
                    Schedule(incident.End, HappeningKind.IncidentEnd, i);
                }
            }
        }
    }

    // The news radio every quarter hour, the music station's advisory every hour, until the day's end (§6.4).
    private void ScheduleRadio()
    {
        foreach (var station in new[] { RadioStation.News, RadioStation.Music })
        {
            for (var at = radio.NextAiring(Now - 1, station); at <= DayEndTime; at = radio.NextAiring(at, station))
            {
                Schedule(at, HappeningKind.RadioAiring, (int)station);
            }
        }
    }

    private void ScheduleStores()
    {
        for (var s = 0; s < stores.Length; s++)
        {
            var open = GameTime.At(Day, stores[s].Entry.Open.Start);
            var close = GameTime.At(Day, stores[s].Entry.Open.End);
            Schedule(open, HappeningKind.StoreOpen, s);
            for (var block = open; block < close; block += BlockSeconds)
            {
                Schedule(Math.Min(block + BlockSeconds, close), HappeningKind.SalesBlock, s, block);
            }

            Schedule(close, HappeningKind.StoreClose, s);
        }
    }

    private int PlannedCages(Trip trip) => trip.Stops.Sum(stop => StopCages(stop.Loads.Select(l => (l.Line, l.Cases))));

    private int LoadSeconds(Trip trip) => (int)Math.Round(PlannedCages(trip) * Numbers.Operations.LoadMinutesPerCage * 60);

    // Unloading takes minutes per cage, faster where the driver knows the store and slower when they're tired (§6.7).
    private (int Total, int FromFatigue) UnloadSeconds(DriverState driver, StoreState store, int cages)
    {
        var operations = Numbers.Operations;
        var known = driver.Entry.KnownStores.Contains(store.Entry.Id, StringComparer.Ordinal) ? operations.KnownStoreUnloadFactor : 1;
        var rested = cages * operations.UnloadMinutesPerCage * 60 * known;
        var fatigue = Numbers.Staff.Fatigue;
        var total = driver.Fatigue > fatigue.SlowAbove ? rested * fatigue.SlowFactor : rested;
        return ((int)Math.Round(total), (int)Math.Round(total) - (int)Math.Round(rested));
    }

    private static ClockTime FirstSlot(StoreState store) => store.Entry.Slots.MinBy(s => s.Start.Seconds).Start;

    // The first slot that hasn't ended by a time of day; a van arriving between slots waits for the next one.
    private static bool TryNextSlot(StoreState store, int timeOfDay, out TimeWindow slot)
    {
        slot = default;
        var found = false;
        foreach (var candidate in store.Entry.Slots)
        {
            if (candidate.End.Seconds > timeOfDay && (!found || candidate.Start.Seconds < slot.Start.Seconds))
            {
                slot = candidate;
                found = true;
            }
        }

        return found;
    }
}
