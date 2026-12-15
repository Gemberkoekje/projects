using System.Globalization;
using GemberMarket.Core.Causes;
using GemberMarket.Core.Events;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Review;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Text;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Game;

/// <summary>The day's flow (BUILD_BRIEF §6.1): plan, run, end with costs and meters, review, the night.</summary>
public sealed partial class GameSession
{
    private static readonly EventKind[] FailureKinds =
    [
        EventKind.SlotMissed,
        EventKind.DeliveryRefused,
        EventKind.ShortDelivered,
        EventKind.ShelfEmptied,
        EventKind.BatchSpoiled,
        EventKind.StockThrownOut,
    ];

    private decimal openingBalance;
    private double[] goodwillAtDayStart = [];

    // The scenario's first morning: the depot and the stores stocked, today's orders as if placed yesterday.
    private void Begin()
    {
        Balance = Scenario.Balance;
        openingBalance = Balance;
        Now = PlanTime(0);
        Log(EventKind.ScenarioStarted, e => e with { Text = Scenario.Id });
        foreach (var stock in Scenario.DepotStock)
        {
            var line = lineIndex[stock.Line];
            Batch.Insert(depot[line], new Batch(stock.Cases, Expiry(line, 0), BatchKind.Depot, Now, nextBatch++));
        }

        foreach (var store in stores)
        {
            for (var i = 0; i < lines.Length; i++)
            {
                var cases = (int)Math.Round(Scenario.StoreStockDays * Forecast(store, i, 0, 0), MidpointRounding.AwayFromZero);
                if (cases > 0)
                {
                    Batch.Insert(store.Lines[i].Batches, new Batch(cases, Expiry(i, 0), BatchKind.Ordered, Now, nextBatch++));
                }
            }
        }

        PlaceOrders(0, initial: true);
        StartPlanPhase(0);
    }

    // The plan phase opens: yesterday's tomorrow is today; announcements; the owners order for tomorrow.
    private void StartPlanPhase(int day)
    {
        Day = day;
        Now = PlanTime(day);
        Phase = DayPhase.Plan;
        goodwillAtDayStart = owners.Select(o => o.Goodwill).ToArray();
        foreach (var store in stores)
        {
            foreach (var state in store.Lines)
            {
                if (day > 0)
                {
                    state.OrderToday = state.OrderTomorrow;
                    state.CoveredToday = state.CoveredTomorrow;
                    state.OrderTomorrow = 0;
                    state.CoveredTomorrow = 0;
                }

                state.SoldToday = 0;
                state.LostToday = 0;
                state.EmptySecondsToday = 0;
                state.RefusalCause = -1;
                state.DepotShortCause = -1;
            }
        }

        foreach (var driver in drivers)
        {
            driver.Knowledge = DriverProfile.NewKnowledge(Content.Map, Content.Traffic, driver.Entry);
            driver.ShiftStart = -1;
            driver.ShiftEnd = -1;
            driver.DrivingToday = 0;
            driver.SinceBreak = 0;
        }

        controlRoom = new TrafficKnowledge(Content.Map.SegmentCount, knowsRushHour: true);
        Log(EventKind.DayStarted, e => e with { Text = WeekdayName(day) });
        for (var i = 0; i < incidents.Length; i++)
        {
            var entry = Scenario.Incidents[i];
            if (entry.Kind != IncidentKind.Accident && entry.AnnouncedDay - 1 == day)
            {
                reported[i] = true;
                var incident = incidents[i];
                Log(EventKind.IncidentAnnounced, e => e with { Incident = incident.Id, Text = $"{incident.Road} {GameTime.Format(incident.Start)}" });
            }
        }

        foreach (var demandEvent in Scenario.DemandEvents.Where(e => e.AnnouncedDay - 1 == day))
        {
            Log(EventKind.DemandEventAnnounced, e => e with { Incident = demandEvent.Id, Text = demandEvent.Name });
        }

        for (var line = 0; line < lines.Length; line++)
        {
            for (var b = depot[line].Count - 1; b >= 0; b--)
            {
                var batch = depot[line][b];
                if (batch.Expiry < day)
                {
                    depot[line].RemoveAt(b);
                    var lineId = lines[line].Id;
                    var cause = AddCause(CauseKind.ShelfLife, "", true, c => c with { Line = lineId, Cases = batch.Cases });
                    Log(EventKind.BatchSpoiled, e => e with { Line = lineId, Cases = batch.Cases, Cause = cause, Text = depotName });
                }
            }
        }

        PlaceOrders(day + 1, initial: false);
    }

    private string WeekdayName(int day) => ((Weekday)((((int)Scenario.StartsOn - 1 + day) % 7) + 1)).ToString();

    // Supplier stock reaches the depot and is paid for (§6.6, §6.12).
    private void ArriveAtDepot(int line, int cases)
    {
        Batch.Insert(depot[line], new Batch(cases, Expiry(line, GameTime.Day(Now)), BatchKind.Depot, Now, nextBatch++));
        var entry = lines[line];
        Log(EventKind.DepotStockArrived, e => e with { Line = entry.Id, Cases = cases });
        Cost(MoneyKind.DepotStock, entry.PurchasePrice * cases, e => e with { Line = entry.Id, Cases = cases });
    }

    // Every trip is back: the clock runs to the day's end; wages, day rates and holding are paid; fatigue changes.
    private void EndTheDay()
    {
        RunThrough(DayEndTime);
        var staff = Numbers.Staff;
        var fatigueBefore = drivers.Select(d => d.Fatigue).ToArray();
        foreach (var driver in drivers)
        {
            var fatigue = staff.Fatigue;
            var change = 0.0;
            var early = false;
            if (driver.ShiftStart >= 0)
            {
                var hours = (driver.ShiftEnd - driver.ShiftStart) / 3600.0;
                var paidHours = (decimal)Math.Max(staff.GuaranteedHours, hours)
                    + ((staff.OvertimeFactor - 1) * (decimal)Math.Max(0, hours - staff.GuaranteedHours));
                Cost(MoneyKind.Wages, Math.Round(staff.WagePerHour * paidHours, 2), e => e with
                {
                    Driver = driver.Entry.Id,
                    Seconds = driver.ShiftEnd - driver.ShiftStart,
                });
                early = GameTime.TimeOfDay(driver.ShiftStart) < fatigue.EarlyStartBefore.Seconds;
                var over = hours - fatigue.LongShiftAfterHours;
                change += early ? fatigue.EarlyStart + (driver.EarlyYesterday ? fatigue.ConsecutiveEarlyStart : 0) : 0;
                change += over > 0 ? fatigue.PerHourOver * over : 0;
                change -= !early && over <= 0 ? fatigue.Rest : 0;
            }
            else
            {
                change -= fatigue.DayOff;
            }

            driver.EarlyYesterday = early;
            var before = driver.Fatigue;
            driver.Fatigue = Math.Clamp(before + change, 0, 100);
            if (driver.Fatigue != before)
            {
                Log(EventKind.FatigueChanged, e => e with { Driver = driver.Entry.Id, Change = driver.Fatigue - before, Level = driver.Fatigue });
            }
        }

        foreach (var vehicle in vehicles)
        {
            Cost(MoneyKind.DayRate, vehicle.Type.DayRate, e => e with { Vehicle = vehicle.Entry.Id });
        }

        var held = depot.Sum(Batch.Total);
        Cost(MoneyKind.Holding, Numbers.Money.HoldingPerCaseDay * held, e => e with { Cases = held });
        Log(EventKind.DayEnded, e => e with { Text = string.Create(CultureInfo.InvariantCulture, $"day {Day + 1}") });
        reviews.Add(BuildReview(fatigueBefore));
        Phase = DayPhase.Review;
    }

    private void NextTheDay()
    {
        if (Day >= Scenario.Days - 1)
        {
            Phase = DayPhase.Ended;
            Log(EventKind.ScenarioEnded, e => e with { Text = Scenario.Id });
            return;
        }

        // The night (the depot's deliveries) belongs to the next day's review.
        openingBalance = Balance;
        dayStartEvent = events.Count;
        RunThrough(PlanTime(Day + 1));
        StartPlanPhase(Day + 1);
    }

    private DayReview BuildReview(double[] fatigueBefore)
    {
        var today = events.Skip(dayStartEvent).ToList();
        return new DayReview
        {
            Day = Day,
            OpeningBalance = openingBalance,
            ClosingBalance = Balance,
            Income = MoneyLines(today, EventKind.PaymentReceived),
            Costs = MoneyLines(today, EventKind.CostIncurred),
            SlotsHit = today.Count(e => e.Kind == EventKind.StopArrived) - today.Count(e => e.Kind == EventKind.SlotMissed),
            SlotsMissed = today.Count(e => e.Kind == EventKind.SlotMissed),
            ShortCases = today.Where(e => e.Kind == EventKind.ShortDelivered).Sum(e => e.Cases),
            SpoiledCases = today.Where(e => e.Kind == EventKind.BatchSpoiled).Sum(e => e.Cases),
            Shelves = stores.SelectMany(s => s.Lines.Select(l => new ShelfLine(s.Entry.Id, l.Line.Id, l.SoldToday, l.LostToday, l.EmptySecondsToday)))
                .ToArray(),
            Failures = today.Where(e => FailureKinds.Contains(e.Kind)).Select(Failure).ToArray(),
            Owners = owners.Select((o, i) => new OwnerMeters(o.Entry.Id, o.Entry.Name, o.Goodwill, o.Goodwill - goodwillAtDayStart[i], o.Credibility))
                .ToArray(),
            Drivers = drivers.Select((d, i) => new DriverMeters(
                    d.Entry.Id,
                    d.Entry.Name,
                    d.Fatigue,
                    d.Fatigue - fatigueBefore[i],
                    d.Trust,
                    d.ShiftStart >= 0 ? (d.ShiftEnd - d.ShiftStart) / 3600.0 : 0,
                    d.DrivingToday / 3600.0))
                .ToArray(),
        };
    }

    private static MoneyLine[] MoneyLines(List<GameEvent> today, EventKind kind) =>
        today.Where(e => e.Kind == kind)
            .GroupBy(e => e.Money)
            .OrderBy(g => g.Key)
            .Select(g => new MoneyLine(g.Key, g.Sum(e => e.Amount)))
            .ToArray();

    // A failure, its message and its chain: its cause, then that cause's parents (the review's two clicks).
    private ReviewFailure Failure(GameEvent failure)
    {
        var chain = new List<CauseStep>();
        if (failure.Cause >= 0)
        {
            var cause = causes[failure.Cause];
            chain.Add(new CauseStep(1, cause));
            chain.AddRange(cause.Parents.Select(p => new CauseStep(2, causes[p])));
        }

        return new ReviewFailure(failure, FailureText(failure), chain);
    }

    private string FailureText(GameEvent failure)
    {
        var key = failure.Kind switch
        {
            EventKind.SlotMissed => GameTextKeys.SlotMissed,
            EventKind.DeliveryRefused => GameTextKeys.DeliveryRefused,
            EventKind.ShortDelivered => GameTextKeys.ShortDelivered,
            EventKind.ShelfEmptied => GameTextKeys.ShelfEmptied,
            EventKind.BatchSpoiled => GameTextKeys.BatchSpoiled,
            _ => GameTextKeys.StockThrownOut,
        };
        var store = stores.FirstOrDefault(s => s.Entry.Id == failure.Store);
        var vehicle = vehicles.FirstOrDefault(v => v.Entry.Id == failure.Vehicle);
        var line = lines.FirstOrDefault(l => l.Id == failure.Line);
        var forLine = failure.Kind == EventKind.StockThrownOut ? lines.FirstOrDefault(l => l.Id == failure.Text)?.Name ?? failure.Text : "";
        return GameTextKeys.Fill(
            Content.EventTexts,
            key,
            ("store", store?.Name ?? failure.Store),
            ("vehicle", vehicle?.Entry.Name ?? failure.Vehicle),
            ("minutes", Math.Max(1, (int)Math.Round(failure.Seconds / 60.0)).ToString(CultureInfo.InvariantCulture)),
            ("cases", failure.Cases.ToString(CultureInfo.InvariantCulture)),
            ("line", line?.Name ?? failure.Line),
            ("time", failure.Kind == EventKind.ShelfEmptied ? failure.Text : GameTime.Clock(failure.Time)),
            ("place", store?.Name ?? (failure.Text.Length > 0 ? failure.Text : depotName)),
            ("for", forLine),
            ("owner", store?.Owner.Entry.Name ?? ""));
    }
}
