using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Events;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Saves;
using GemberMarket.Core.Stores;
using GemberMarket.Core.Text;

namespace GemberMarket.Core.Game;

/// <summary>Commands (BUILD_BRIEF §5.3): each is checked in full before anything changes.</summary>
public sealed partial class GameSession
{
    /// <summary>
    /// Carries out a command, or refuses it with every reason that applies. Accepted commands go into the save with the
    /// game time they were given at.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns>The events it caused, or why it was refused.</returns>
    public CommandResult Handle(GameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var at = Now;
        var step = ran;
        var before = events.Count;
        var rejections = new List<Rejection>();
        switch (command)
        {
            case CreateTrip create:
                DoCreateTrip(create, rejections);
                break;
            case AddStop add:
                DoAddStop(add, rejections);
                break;
            case MoveStop move:
                DoMoveStop(move, rejections);
                break;
            case RemoveStop remove:
                DoRemoveStop(remove, rejections);
                break;
            case SetLoad load:
                DoSetLoad(load, rejections);
                break;
            case SetDeparture departure:
                DoSetDeparture(departure, rejections);
                break;
            case AssignDriver assign:
                DoAssignDriver(assign, rejections);
                break;
            case DeleteTrip delete:
                DoDeleteTrip(delete, rejections);
                break;
            case OrderDepotStock order:
                DoOrderDepotStock(order, rejections);
                break;
            case StartDay:
                DoStartDay(rejections);
                break;
            case SetAutoPause pause:
                autoPause.Clear();
                autoPause.UnionWith(pause.Kinds.Where(k => k != EventKind.None));
                Log(EventKind.AutoPauseSet, e => e with { Text = string.Join(",", autoPause.Order()) });
                break;
            case EndDay:
                DoEndDay(rejections);
                break;
            case NextDay:
                if (RequirePhase(DayPhase.Review, rejections))
                {
                    NextTheDay();
                }

                break;
            default:
                throw new ArgumentException($"No handler for {command.GetType().Name}.", nameof(command));
        }

        if (rejections.Count > 0)
        {
            if (events.Count != before)
            {
                throw new InvalidOperationException($"{command.GetType().Name} logged events before it was refused.");
            }

            return new CommandResult { Rejections = rejections };
        }

        commands.Add(new LoggedCommand { Time = at, Step = step, Command = command });
        return new CommandResult { Events = events.Skip(before).ToArray() };
    }

    private void DoCreateTrip(CreateTrip command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections))
        {
            return;
        }

        var vehicle = vehicles.FirstOrDefault(v => v.Entry.Id == command.Vehicle);
        var driver = drivers.FirstOrDefault(d => d.Entry.Id == command.Driver);
        if (vehicle is null)
        {
            Reject(rejections, RejectReason.UnknownVehicle, ("vehicle", command.Vehicle));
        }

        if (driver is null)
        {
            Reject(rejections, RejectReason.UnknownDriver, ("driver", command.Driver));
        }

        CheckDeparture(command.Depart, rejections);
        if (vehicle is null || driver is null || rejections.Count > 0)
        {
            return;
        }

        var trip = new Trip(trips.Count, $"trip-{++tripNumber}", Day, vehicle, driver, GameTime.At(Day, command.Depart));
        trips.Add(trip);
        Log(EventKind.TripCreated, e => e with
        {
            Trip = trip.Id,
            Vehicle = vehicle.Entry.Id,
            Driver = driver.Entry.Id,
            Text = GameTime.Clock(trip.Depart),
        });
    }

    private void DoAddStop(AddStop command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections) || !TryFindTrip(command.Trip, rejections, out var trip))
        {
            return;
        }

        var store = stores.FirstOrDefault(s => s.Entry.Id == command.Store);
        if (store is null)
        {
            Reject(rejections, RejectReason.UnknownStore, ("store", command.Store));
            return;
        }

        if (command.Index < 0 || command.Index > trip.Stops.Count)
        {
            Reject(rejections, RejectReason.BadStopIndex, ("trip", trip.Id), ("index", Number(command.Index)));
            return;
        }

        var slot = FirstSlot(store);
        var profile = Routing.DriverProfile.Create(Content.Map, Content.Traffic, trip.Driver.Entry, trip.Vehicle.Class);
        if (!router.TryPlan(depotNode, store.Node, GameTime.At(Day, slot), PlanTime(Day), profile, scratchPlan))
        {
            Reject(rejections, RejectReason.NoRoute, ("vehicle", trip.Vehicle.Entry.Name), ("store", store.Name), ("time", slot.ToString()));
            return;
        }

        trip.Stops.Insert(command.Index, new TripStop(store));
        Changed(trip, $"stop {command.Index} {store.Entry.Id} added");
    }

    private void DoMoveStop(MoveStop command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections) || !TryFindTrip(command.Trip, rejections, out var trip))
        {
            return;
        }

        foreach (var index in new[] { command.From, command.To })
        {
            if (index < 0 || index >= trip.Stops.Count)
            {
                Reject(rejections, RejectReason.BadStopIndex, ("trip", trip.Id), ("index", Number(index)));
                return;
            }
        }

        var stop = trip.Stops[command.From];
        trip.Stops.RemoveAt(command.From);
        trip.Stops.Insert(command.To, stop);
        Changed(trip, $"stop {command.From} moved to {command.To}");
    }

    private void DoRemoveStop(RemoveStop command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections) || !TryFindTrip(command.Trip, rejections, out var trip))
        {
            return;
        }

        if (command.Index < 0 || command.Index >= trip.Stops.Count)
        {
            Reject(rejections, RejectReason.BadStopIndex, ("trip", trip.Id), ("index", Number(command.Index)));
            return;
        }

        trip.Stops.RemoveAt(command.Index);
        Changed(trip, $"stop {command.Index} removed");
    }

    private void DoSetLoad(SetLoad command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections) || !TryFindTrip(command.Trip, rejections, out var trip))
        {
            return;
        }

        if (command.Stop < 0 || command.Stop >= trip.Stops.Count)
        {
            Reject(rejections, RejectReason.BadStopIndex, ("trip", trip.Id), ("index", Number(command.Stop)));
            return;
        }

        if (!lineIndex.TryGetValue(command.Line, out var line))
        {
            Reject(rejections, RejectReason.UnknownLine, ("line", command.Line));
            return;
        }

        if (command.Cases < 0)
        {
            Reject(rejections, RejectReason.NegativeCases);
            return;
        }

        var entry = lines[line];
        var stop = trip.Stops[command.Stop];
        var store = stop.Store;
        if (entry.Temperature != trip.Vehicle.Type.Temperature)
        {
            Reject(
                rejections,
                RejectReason.WrongTemperatureClass,
                ("vehicle", trip.Vehicle.Entry.Name),
                ("class", Lower(trip.Vehicle.Type.Temperature)),
                ("line", entry.Name),
                ("lineClass", Lower(entry.Temperature)));
            return;
        }

        var change = command.Cases - stop.Cases(line);
        var cages = TripCages(trip, stop, line, command.Cases);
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

        var depotCases = Batch.Total(depot[line]);
        if (change > 0 && PlannedLine(line) + change > depotCases)
        {
            Reject(rejections, RejectReason.DepotStockTooLow, ("cases", Number(depotCases)), ("line", entry.Name));
        }

        var state = store.Lines[line];
        var beyondOrders = PlannedFor(store, line) + change - state.DueToday - state.DueTomorrow;
        var cap = ExtraCap(store, line);
        if (change > 0 && beyondOrders > cap)
        {
            Reject(rejections, RejectReason.ExceedsExtraStockCap, ("store", store.Name), ("cases", Number(cap)), ("line", entry.Name));
        }

        var room = store.RoomOf(entry.Temperature);
        if (change > 0 && PlannedFor(store, entry.Temperature) + change > room)
        {
            Reject(rejections, RejectReason.ExceedsStoreRoom, ("store", store.Name), ("cases", Number(room)), ("class", Lower(entry.Temperature)));
        }

        if (rejections.Count > 0)
        {
            return;
        }

        var load = stop.Loads.FirstOrDefault(l => l.Line == line);
        if (command.Cases == 0)
        {
            stop.Loads.RemoveAll(l => l.Line == line);
        }
        else if (load is null)
        {
            stop.Loads.Add(new StopLoad(line, command.Cases));
        }
        else
        {
            load.Cases = command.Cases;
        }

        Changed(trip, $"stop {command.Stop} {store.Entry.Id} {entry.Id} {command.Cases}");
    }

    private void DoSetDeparture(SetDeparture command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections) || !TryFindTrip(command.Trip, rejections, out var trip))
        {
            return;
        }

        CheckDeparture(command.Depart, rejections);
        if (rejections.Count == 0)
        {
            trip.Depart = GameTime.At(Day, command.Depart);
            Changed(trip, $"departs {command.Depart}");
        }
    }

    private void DoAssignDriver(AssignDriver command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections) || !TryFindTrip(command.Trip, rejections, out var trip))
        {
            return;
        }

        var driver = drivers.FirstOrDefault(d => d.Entry.Id == command.Driver);
        if (driver is null)
        {
            Reject(rejections, RejectReason.UnknownDriver, ("driver", command.Driver));
            return;
        }

        trip.Driver = driver;
        Changed(trip, $"driver {driver.Entry.Id}");
    }

    private void DoDeleteTrip(DeleteTrip command, List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections) || !TryFindTrip(command.Trip, rejections, out var trip))
        {
            return;
        }

        trip.Deleted = true;
        Log(EventKind.TripDeleted, e => e with { Trip = trip.Id });
    }

    private void DoOrderDepotStock(OrderDepotStock command, List<Rejection> rejections)
    {
        if (Phase is not (DayPhase.Plan or DayPhase.Running))
        {
            RequirePhase(DayPhase.Plan, rejections);
            return;
        }

        if (!lineIndex.TryGetValue(command.Line, out var line))
        {
            Reject(rejections, RejectReason.UnknownLine, ("line", command.Line));
            return;
        }

        if (command.Cases <= 0)
        {
            Reject(rejections, RejectReason.NegativeCases);
            return;
        }

        var arrives = GameTime.At(Day + lines[line].LeadDays, Numbers.Operations.DepotStockArrivesAt);
        Schedule(arrives, HappeningKind.DepotArrival, line, command.Cases);
        Log(EventKind.DepotStockOrdered, e => e with { Line = lines[line].Id, Cases = command.Cases, Text = GameTime.Format(arrives) });
    }

    private void DoStartDay(List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Plan, rejections))
        {
            return;
        }

        var estimates = CheckPlan(rejections);
        if (rejections.Count == 0)
        {
            CommitPlan(estimates);
        }
    }

    private void DoEndDay(List<Rejection> rejections)
    {
        if (!RequirePhase(DayPhase.Running, rejections))
        {
            return;
        }

        var stillOut = trips.FirstOrDefault(t => t.Day == Day && !t.Deleted && !t.Back);
        if (stillOut is not null)
        {
            Reject(rejections, RejectReason.TripsStillOut, ("trip", stillOut.Id));
            return;
        }

        EndTheDay();
    }

    private void CheckDeparture(ClockTime depart, List<Rejection> rejections)
    {
        if (depart.Seconds < Numbers.Clock.PlanTime.Seconds || depart.Seconds >= Numbers.Clock.DayEnd.Seconds)
        {
            Reject(rejections, RejectReason.DepartureOutsideDay, ("time", Numbers.Clock.PlanTime.ToString()));
        }
    }

    private bool RequirePhase(DayPhase phase, List<Rejection> rejections)
    {
        if (Phase == phase)
        {
            return true;
        }

        Reject(rejections, RejectReason.WrongPhase, ("text", Lower(Phase)));
        return false;
    }

    private bool TryFindTrip(string id, List<Rejection> rejections, [MaybeNullWhen(false)] out Trip trip)
    {
        trip = trips.FirstOrDefault(t => t.Id == id && t.Day == Day && !t.Deleted);
        if (trip is null)
        {
            Reject(rejections, RejectReason.UnknownTrip, ("trip", id));
            return false;
        }

        return true;
    }

    private void Changed(Trip trip, string what) =>
        Log(EventKind.TripChanged, e => e with { Trip = trip.Id, Vehicle = trip.Vehicle.Entry.Id, Driver = trip.Driver.Entry.Id, Text = what });

    private void Reject(List<Rejection> rejections, RejectReason reason, params (string Token, string Value)[] values) =>
        rejections.Add(new Rejection(reason, GameTextKeys.Fill(Content.RejectionTexts, GameTextKeys.RejectionKey(reason), values)));

    // The cases of a line planned on today's trips.
    private int PlannedLine(int line) =>
        TodaysTrips().Sum(t => t.Stops.Sum(s => s.Cases(line)));

    // The cases of a line planned for a store on today's trips.
    private int PlannedFor(StoreState store, int line) =>
        TodaysTrips().Sum(t => t.Stops.Where(s => s.Store == store).Sum(s => s.Cases(line)));

    private int PlannedFor(StoreState store, TemperatureClass temperature) =>
        TodaysTrips().Sum(t => t.Stops.Where(s => s.Store == store).Sum(s => s.Loads.Where(l => lines[l.Line].Temperature == temperature).Sum(l => l.Cases)));

    private IEnumerable<Trip> TodaysTrips() => trips.Where(t => t.Day == Day && !t.Deleted);

    // The roll cages a trip needs if one stop's load of a line were changed: each stop rounds up on its own (§6.7).
    private int TripCages(Trip trip, TripStop changed, int line, int cases) =>
        trip.Stops.Sum(stop => StopCages(stop.Loads.Select(l => (l.Line, stop == changed && l.Line == line ? cases : l.Cases))
            .Concat(stop == changed && stop.Loads.All(l => l.Line != line) ? [(line, cases)] : [])));

    private int StopCages(IEnumerable<(int Line, int Cases)> loads)
    {
        var cages = 0.0;
        foreach (var (line, cases) in loads)
        {
            cages += (double)cases / lines[line].CasesPerCage;
        }

        return (int)Math.Ceiling(cages - 1e-9);
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Lower<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();
}
