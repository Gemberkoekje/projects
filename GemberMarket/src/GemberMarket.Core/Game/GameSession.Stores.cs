using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GemberMarket.Core.Causes;
using GemberMarket.Core.Events;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Stores;
using GemberMarket.Core.Text;

namespace GemberMarket.Core.Game;

/// <summary>Stores, stock and demand (BUILD_BRIEF §6.5, §6.6, §6.9).</summary>
public sealed partial class GameSession
{
    private const string ForOrder = "order";
    private const string ForEarly = "early";
    private const string ForExtra = "extra";

    /// <summary>Expected demand for a line in a store on a day, with the demand events known at a day's plan time.</summary>
    /// <param name="store">The store's id.</param>
    /// <param name="line">The line's id.</param>
    /// <param name="day">The game day, from 0.</param>
    /// <returns>Cases; 0 for a line or store not in the scenario.</returns>
    public double Forecast(string store, string line, int day)
    {
        var state = stores.FirstOrDefault(s => s.Entry.Id == store);
        return state is null || !lineIndex.TryGetValue(line, out var index) ? 0 : Forecast(state, index, day, Day);
    }

    /// <summary>The cases of a line still due at a store today: today's order less what has come.</summary>
    public int DueToday(string store, string line) => TryStoreLine(store, line, out var state) ? state.DueToday : 0;

    /// <summary>The cases of tomorrow's order not yet brought early.</summary>
    public int DueTomorrow(string store, string line) => TryStoreLine(store, line, out var state) ? state.DueTomorrow : 0;

    /// <summary>The cases of a line on a store's shelves and in its backroom.</summary>
    public int StoreStock(string store, string line) => TryStoreLine(store, line, out var state) ? state.Stock : 0;

    /// <summary>The cases of a line at the depot.</summary>
    public int DepotStock(string line) => lineIndex.TryGetValue(line, out var index) ? Batch.Total(depot[index]) : 0;

    /// <summary>An owner's goodwill, 0 to 100.</summary>
    public double Goodwill(string owner) => owners.FirstOrDefault(o => o.Entry.Id == owner)?.Goodwill ?? 0;

    /// <summary>A driver's fatigue, 0 to 100.</summary>
    public double Fatigue(string driver) => drivers.FirstOrDefault(d => d.Entry.Id == driver)?.Fatigue ?? 0;

    private bool TryStoreLine(string store, string line, [MaybeNullWhen(false)] out StoreLineState state)
    {
        var found = stores.FirstOrDefault(s => s.Entry.Id == store);
        if (found is null || !lineIndex.TryGetValue(line, out var index))
        {
            state = null;
            return false;
        }

        state = found.Lines[index];
        return true;
    }

    // Expected demand from the known drivers, without noise (§6.5): what owners order from and the player sees.
    private double Forecast(StoreState store, int line, int day, int knownBy) =>
        store.Lines[line].CasesPerDay * WeekdayFactor(day) * EventFactor(store, line, day, knownBy);

    private double WeekdayFactor(int day) =>
        Numbers.Demand.WeekdayFactors[((int)Scenario.StartsOn - 1 + day) % 7];

    // The demand events on a day for a store and line; with knownBy ≥ 0 only those announced by that day's plan time.
    private double EventFactor(StoreState store, int line, int day, int knownBy)
    {
        var factor = 1.0;
        foreach (var demandEvent in Scenario.DemandEvents)
        {
            if (Applies(demandEvent, store, line, day) && (knownBy < 0 || (demandEvent.AnnouncedDay >= 1 && demandEvent.AnnouncedDay - 1 <= knownBy)))
            {
                factor *= demandEvent.Factor;
            }
        }

        return factor;
    }

    private bool Applies(Content.DemandEventEntry demandEvent, StoreState store, int line, int day) =>
        day >= demandEvent.FromDay - 1 && day <= demandEvent.ToDay - 1
        && (demandEvent.Stores.Count == 0 || demandEvent.Stores.Contains(store.Entry.Id, StringComparer.Ordinal))
        && (demandEvent.Lines.Count == 0 || demandEvent.Lines.Contains(lines[line].Id, StringComparer.Ordinal));

    // Demand in a block (§6.5): base × weekday × the block's share of the day profile × events × the day's noise, rounded
    // stochastically. Every draw is keyed by store, line and time, so any plan meets the same customers.
    private int Demand(StoreState store, int line, int start, int end)
    {
        var day = GameTime.Day(start);
        var from = GameTime.TimeOfDay(start);
        var share = store.ProfileTotal <= 0 ? 0 : ProfileIntegral(from, from + (end - start)) / store.ProfileTotal;
        var key = DemandKey(store, line);
        var noise = 1 + (Numbers.Demand.Noise * ((2 * CounterRandom.Unit(Seed, RandomStream.Demand, key, day, 0)) - 1));
        var expected = store.Lines[line].CasesPerDay * WeekdayFactor(day) * share * EventFactor(store, line, day, -1) * noise;
        var whole = Math.Floor(expected);
        var extra = CounterRandom.Unit(Seed, RandomStream.Demand, key, start / BlockSeconds, 1) < expected - whole ? 1 : 0;
        return (int)whole + extra;
    }

    private long DemandKey(StoreState store, int line) =>
        (store.Index * 1000L) + Content.Lines.Lines.ToList().FindIndex(l => l.Id == lines[line].Id);

    // The integral of the day profile between two times of day, in factor-seconds.
    private double ProfileIntegral(int from, int to)
    {
        var points = Numbers.Demand.DayProfile;
        var total = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            double x0 = points[i - 1].At.Seconds, x1 = points[i].At.Seconds;
            var a = Math.Max(from, x0);
            var b = Math.Min(to, x1);
            if (b <= a || x1 <= x0)
            {
                continue;
            }

            double At(double x) => points[i - 1].Factor + ((points[i].Factor - points[i - 1].Factor) * (x - x0) / (x1 - x0));
            total += (At(a) + At(b)) / 2 * (b - a);
        }

        return total;
    }

    // The owners order for a day (§6.6): enough for target days of their forecast, skewed by personality, less the stock
    // they expect to have then; capped by the room unless they ignore it.
    private void PlaceOrders(int forDay, bool initial)
    {
        var balance = Numbers.Orders;
        foreach (var store in stores)
        {
            var personality = store.Owner.Personality;
            var projected = new double[lines.Length];
            var want = new double[lines.Length];
            for (var i = 0; i < lines.Length; i++)
            {
                var state = store.Lines[i];
                projected[i] = initial ? state.Stock : Math.Max(0, state.Stock + state.DueToday - Forecast(store, i, Day, Day));
                want[i] = Math.Max(0, (personality.ForecastFactor * balance.TargetDays * Forecast(store, i, forDay, Day)) - projected[i]);
            }

            if (!personality.IgnoresRoom)
            {
                foreach (var temperature in new[] { TemperatureClass.Ambient, TemperatureClass.Chilled })
                {
                    var of = Enumerable.Range(0, lines.Length).Where(i => lines[i].Temperature == temperature).ToArray();
                    var held = of.Sum(i => projected[i]);
                    var wanted = of.Sum(i => want[i]);
                    var room = store.RoomOf(temperature);
                    if (wanted > 0 && held + wanted > room)
                    {
                        var scale = Math.Max(0, room - held) / wanted;
                        foreach (var i in of)
                        {
                            want[i] *= scale;
                        }
                    }
                }
            }

            for (var i = 0; i < lines.Length; i++)
            {
                var cases = (int)Math.Floor(want[i] + 0.5);
                if (initial)
                {
                    store.Lines[i].OrderToday = cases;
                }
                else
                {
                    store.Lines[i].OrderTomorrow = cases;
                }

                var line = lines[i].Id;
                Log(EventKind.OrderPlaced, e => e with
                {
                    Store = store.Entry.Id,
                    Line = line,
                    Cases = cases,
                    Text = string.Create(CultureInfo.InvariantCulture, $"day {forDay + 1}"),
                });
            }
        }
    }

    // At opening, goods past their date go (§6.5), with the blame by what kind of stock they were.
    private void OpenStore(StoreState store)
    {
        Log(EventKind.StoreOpened, e => e with { Store = store.Entry.Id });
        foreach (var state in store.Lines)
        {
            for (var b = state.Batches.Count - 1; b >= 0; b--)
            {
                var batch = state.Batches[b];
                if (batch.Expiry >= Day)
                {
                    continue;
                }

                state.Batches.RemoveAt(b);
                var (kind, blamed) = batch.Kind switch
                {
                    BatchKind.Early => (CauseKind.EarlyDelivery, false),
                    BatchKind.Extra => (CauseKind.OverDelivery, true),
                    _ => (CauseKind.OwnerOverOrder, store.Owner.Personality.BlamesOwnWaste),
                };
                var cause = AddCause(kind, "", true, c => c with { Store = store.Entry.Id, Line = state.Line.Id, Cases = batch.Cases });
                Log(EventKind.BatchSpoiled, e => e with { Store = store.Entry.Id, Line = state.Line.Id, Cases = batch.Cases, Cause = cause });
                if (blamed)
                {
                    ChangeGoodwill(store, -Numbers.Goodwill.WastePerCase * batch.Cases * store.Owner.Personality.GoodwillFactor, cause);
                }
            }
        }
    }

    // A block's sales, oldest stock first; selling unpaid stock pays for it (§6.6).
    private void Sell(StoreState store, int start)
    {
        var close = GameTime.At(Day, store.Entry.Open.End);
        var end = Math.Min(start + BlockSeconds, close);
        for (var i = 0; i < lines.Length; i++)
        {
            var state = store.Lines[i];
            var demand = Demand(store, i, start, end);
            if (demand == 0)
            {
                continue;
            }

            var sold = 0;
            var unpaid = 0;
            while (sold < demand && state.Batches.Count > 0)
            {
                var batch = state.Batches[0];
                var take = Math.Min(batch.Cases, demand - sold);
                sold += take;
                if (!batch.Paid)
                {
                    unpaid += take;
                }

                batch.Cases -= take;
                if (batch.Cases == 0)
                {
                    state.Batches.RemoveAt(0);
                }
            }

            state.SoldToday += sold;
            var line = lines[i];
            Income(MoneyKind.Sales, line.WholesalePrice * unpaid, e => e with { Store = store.Entry.Id, Line = line.Id, Cases = unpaid });
            var lost = demand - sold;
            if (lost == 0)
            {
                continue;
            }

            state.LostToday += lost;
            state.LostInSpell += lost;
            if (state.EmptySince < 0)
            {
                var since = start + (int)((end - start) * (double)sold / demand);
                state.EmptySince = since;
                state.EmptyCause = ShelfEmptiedCause(store, i, since);
                Log(EventKind.ShelfEmptied, e => e with
                {
                    Store = store.Entry.Id,
                    Line = line.Id,
                    Cause = state.EmptyCause,
                    Text = GameTime.Clock(since),
                });
            }
        }
    }

    // An empty spell ends: the lost sales and the goodwill it cost (§6.9).
    private void EndEmptySpell(StoreState store, StoreLineState state, bool restocked)
    {
        var seconds = Now - state.EmptySince;
        state.EmptySecondsToday += seconds;
        if (restocked)
        {
            Log(EventKind.ShelfRestocked, e => e with { Store = store.Entry.Id, Line = state.Line.Id, Seconds = seconds });
        }

        if (state.LostInSpell > 0)
        {
            Log(EventKind.LostSales, e => e with
            {
                Store = store.Entry.Id,
                Line = state.Line.Id,
                Cases = state.LostInSpell,
                Seconds = seconds,
                Cause = state.EmptyCause,
            });
        }

        ChangeGoodwill(
            store, -Numbers.Goodwill.EmptyShelfPerHour * seconds / 3600.0 * store.Owner.Personality.GoodwillFactor, state.EmptyCause);
        state.EmptySince = -1;
        state.LostInSpell = 0;
    }

    // At closing: empty spells end, and what never came of today's order is a short delivery (§6.6).
    private void CloseStore(StoreState store)
    {
        foreach (var state in store.Lines)
        {
            if (state.EmptySince >= 0)
            {
                EndEmptySpell(store, state, restocked: false);
            }

            Log(EventKind.DaySales, e => e with
            {
                Store = store.Entry.Id,
                Line = state.Line.Id,
                Cases = state.SoldToday,
                Seconds = state.EmptySecondsToday,
            });
            var due = state.DueToday;
            if (due == 0)
            {
                state.ShortYesterday = -1;
                continue;
            }

            var reason = ShortReason(store, state.Index);
            Log(EventKind.ShortDelivered, e => e with { Store = store.Entry.Id, Line = state.Line.Id, Cases = due, Cause = reason });
            if (causes[reason].Foreseeable)
            {
                ChangeGoodwill(store, -Numbers.Goodwill.ShortPerCase * due * store.Owner.Personality.GoodwillFactor, reason);
            }

            state.ShortYesterday = AddCause(CauseKind.ShortDelivered, "", causes[reason].Foreseeable, c => c with
            {
                Store = store.Entry.Id,
                Line = state.Line.Id,
                Cases = due,
                Parents = Roots(reason),
            });
        }

        Log(EventKind.StoreClosed, e => e with { Store = store.Entry.Id });
    }

    // Why today's order for a line wasn't complete by closing.
    private int ShortReason(StoreState store, int line)
    {
        var state = store.Lines[line];
        if (state.RefusalCause >= 0)
        {
            return state.RefusalCause;
        }

        return state.DepotShortCause >= 0 ? state.DepotShortCause : NotPlannedCause(store, line, state.DueToday);
    }

    // No stop, too little, or nothing at the depot to send.
    private int NotPlannedCause(StoreState store, int line, int due)
    {
        var planned = TodaysTrips().Sum(t => t.Stops.Where(s => s.Store == store).Sum(s => s.Cases(line)));
        var ordered = stores.Sum(s => s.Lines[line].OrderToday);
        if (planned == 0 && depotAtDayStart[line] < ordered)
        {
            return AddCause(CauseKind.DepotStockout, "", true, c => c with
            {
                Store = store.Entry.Id,
                Line = lines[line].Id,
                Cases = ordered - depotAtDayStart[line],
            });
        }

        var variant = planned == 0 ? GameTextKeys.NoStop : GameTextKeys.TooLittle;
        return AddCause(CauseKind.NotPlanned, variant, true, c => c with { Store = store.Entry.Id, Line = lines[line].Id, Cases = due });
    }

    // Why a shelf ran empty (§5.4): if the order isn't complete, what kept it away; if it is, why customers wanted more.
    private int ShelfEmptiedCause(StoreState store, int line, int at)
    {
        var state = store.Lines[line];
        if (state.DueToday > 0)
        {
            if (state.RefusalCause >= 0)
            {
                return state.RefusalCause;
            }

            if (state.DepotShortCause >= 0)
            {
                return state.DepotShortCause;
            }

            var pending = TodaysTrips()
                .SelectMany(t => t.Stops.Select(s => (Trip: t, Stop: s)))
                .Where(x => x.Stop.Store == store && x.Stop.State == StopState.Pending && x.Stop.Cases(line) > 0)
                .OrderBy(x => x.Stop.PlannedDone)
                .ToList();
            if (pending.Count > 0)
            {
                var (trip, stop) = pending[0];
                if (stop.PlannedDone <= at)
                {
                    return AddCause(CauseKind.LateArrival, "", trip.Ledger.All(p => causes[p].Foreseeable), c => c with
                    {
                        Store = store.Entry.Id,
                        Line = lines[line].Id,
                        Trip = trip.Id,
                        Vehicle = trip.Vehicle.Entry.Id,
                        Seconds = at - stop.PlannedDone,
                        Parents = [.. trip.Ledger],
                    });
                }

                return AddCause(CauseKind.NotPlanned, GameTextKeys.Later, true, c => c with
                {
                    Store = store.Entry.Id,
                    Line = lines[line].Id,
                    Trip = trip.Id,
                    Seconds = stop.PlannedDone,
                });
            }

            return NotPlannedCause(store, line, state.DueToday);
        }

        if (state.ShortYesterday >= 0)
        {
            return state.ShortYesterday;
        }

        var spike = Scenario.DemandEvents.FirstOrDefault(e => e.Factor > 1 && Applies(e, store, line, Day));
        if (spike is not null)
        {
            return AddCause(CauseKind.DemandSpike, "", spike.AnnouncedDay >= 1 && spike.AnnouncedDay - 1 <= Day, c => c with
            {
                Store = store.Entry.Id,
                Line = lines[line].Id,
                Incident = spike.Id,
            });
        }

        return AddCause(CauseKind.DemandVariation, "", false, c => c with { Store = store.Entry.Id, Line = lines[line].Id });
    }

    // Goods into a store (§6.6): today's order first, then tomorrow's (early), then extra up to the cap. Today's goods
    // may make room by throwing out unpaid stock; early and extra goods only take free room. The rest stays on the van.
    private void Deliver(Trip trip, TripStop stop)
    {
        var store = stop.Store;
        var forToday = false;
        var shortToday = new bool[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            var state = store.Lines[i];
            var cases = Math.Min(Batch.Total(stop.Cargo[i]), state.DueToday);
            if (cases == 0)
            {
                continue;
            }

            var temperature = lines[i].Temperature;
            var free = store.RoomOf(temperature) - store.StockOf(temperature);
            if (cases > free)
            {
                MakeRoom(store, temperature, cases - free, i);
                free = store.RoomOf(temperature) - store.StockOf(temperature);
            }

            var taken = Accept(trip, stop, i, Math.Min(cases, Math.Max(0, free)), BatchKind.Ordered, ForOrder);
            state.CoveredToday += taken;
            forToday |= taken > 0;
            Income(MoneyKind.Delivery, lines[i].WholesalePrice * taken, e => e with
            {
                Trip = trip.Id,
                Store = store.Entry.Id,
                Line = lines[i].Id,
                Cases = taken,
            });
            shortToday[i] = taken < cases;
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var state = store.Lines[i];
            var cases = Math.Min(Batch.Total(stop.Cargo[i]), state.DueTomorrow);
            if (cases > 0)
            {
                state.CoveredTomorrow += Accept(trip, stop, i, Math.Min(cases, FreeRoom(store, i)), BatchKind.Early, ForEarly);
            }
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var cases = Batch.Total(stop.Cargo[i]);
            if (cases > 0)
            {
                Accept(trip, stop, i, Math.Min(cases, Math.Min(ExtraCap(store, i), FreeRoom(store, i))), BatchKind.Extra, ForExtra);
            }
        }

        // What the store wouldn't take goes back on the van, refused once; if any of it was for today's order, that
        // refusal is why the order is short.
        for (var i = 0; i < lines.Length; i++)
        {
            var left = Batch.Total(stop.Cargo[i]);
            if (left == 0)
            {
                continue;
            }

            var cause = Refuse(trip, stop, i, left);
            if (shortToday[i] && store.Lines[i].RefusalCause < 0)
            {
                store.Lines[i].RefusalCause = cause;
            }
        }

        if (forToday)
        {
            ChangeGoodwill(store, Numbers.Goodwill.OnTime, -1);
        }
    }

    private int FreeRoom(StoreState store, int line)
    {
        var temperature = lines[line].Temperature;
        return Math.Max(0, store.RoomOf(temperature) - store.StockOf(temperature));
    }

    // Moves cases from the van to the store as one kind of stock; returns how many.
    private int Accept(Trip trip, TripStop stop, int line, int cases, BatchKind kind, string what)
    {
        if (cases <= 0)
        {
            return 0;
        }

        var state = stop.Store.Lines[line];
        var taken = Take(stop.Cargo[line], cases, state.Batches, kind);
        Log(EventKind.Delivered, e => e with
        {
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Store = stop.Store.Entry.Id,
            Line = lines[line].Id,
            Cases = taken,
            Text = what,
        });
        if (state.EmptySince >= 0 && state.Stock > 0)
        {
            EndEmptySpell(stop.Store, state, restocked: true);
        }

        return taken;
    }

    private int Refuse(Trip trip, TripStop stop, int line, int cases)
    {
        var store = stop.Store;
        var cause = AddCause(CauseKind.BackroomFull, "", true, c => c with { Store = store.Entry.Id, Line = lines[line].Id, Trip = trip.Id, Cases = cases });
        Log(EventKind.DeliveryRefused, e => e with { Trip = trip.Id, Store = store.Entry.Id, Line = lines[line].Id, Cases = cases, Cause = cause });
        return cause;
    }

    // Unpaid stock of a temperature class goes to make room for ordered goods: extra before early, oldest first (§6.6).
    private void MakeRoom(StoreState store, TemperatureClass temperature, int needed, int forLine)
    {
        foreach (var kind in new[] { BatchKind.Extra, BatchKind.Early })
        {
            var candidates = store.Lines
                .Where(l => l.Line.Temperature == temperature)
                .SelectMany(l => l.Batches.Where(b => b.Kind == kind).Select(b => (State: l, Batch: b)))
                .OrderBy(x => x.Batch.Arrived)
                .ThenBy(x => x.Batch.Order)
                .ToList();
            foreach (var (state, batch) in candidates)
            {
                if (needed <= 0)
                {
                    return;
                }

                var cases = Math.Min(batch.Cases, needed);
                needed -= cases;
                batch.Cases -= cases;
                if (batch.Cases == 0)
                {
                    state.Batches.Remove(batch);
                }

                var cause = AddCause(CauseKind.MadeRoom, "", true, c => c with { Store = store.Entry.Id, Line = state.Line.Id, Cases = cases });
                Log(EventKind.StockThrownOut, e => e with
                {
                    Store = store.Entry.Id,
                    Line = state.Line.Id,
                    Cases = cases,
                    Cause = cause,
                    Text = lines[forLine].Id,
                });
                ChangeGoodwill(store, -Numbers.Goodwill.MadeRoomPerCase * cases * store.Owner.Personality.GoodwillFactor, cause);
            }
        }
    }

    // Extra stock of a line may cover at most part of a day's forecast, less the extra the store still holds (§6.6).
    private int ExtraCap(StoreState store, int line)
    {
        var held = store.Lines[line].Batches.Where(b => b.Kind == BatchKind.Extra).Sum(b => b.Cases);
        return Math.Max(0, (int)Math.Floor(Numbers.Demand.ExtraStockCapDays * Forecast(store, line, Day, Day)) - held);
    }

    // Moves up to a number of cases, oldest first, from one batch list to another as a kind; returns how many moved.
    private int Take(List<Batch> from, int cases, List<Batch> to, BatchKind kind)
    {
        var moved = 0;
        while (moved < cases && from.Count > 0)
        {
            var batch = from[0];
            var take = Math.Min(batch.Cases, cases - moved);
            Batch.Insert(to, new Batch(take, batch.Expiry, kind, Now, nextBatch++));
            moved += take;
            batch.Cases -= take;
            if (batch.Cases == 0)
            {
                from.RemoveAt(0);
            }
        }

        return moved;
    }

    // The last day a line's batch may be sold if it reached the depot on a day; ambient goods keep.
    private int Expiry(int line, int arrivedDay) =>
        lines[line].ShelfLifeDays > 0 ? arrivedDay + lines[line].ShelfLifeDays - 1 : int.MaxValue;
}
