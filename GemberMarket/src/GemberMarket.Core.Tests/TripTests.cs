using GemberMarket.Core.Causes;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Events;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>Trips on the clock (BUILD_BRIEF §5.2, §6.4, §6.7, §6.8): loading, slots, delay causes, the radio, breaks.</summary>
public sealed class TripTests
{
    [Fact]
    public void AVanLoadsBeforeItLeaves()
    {
        var session = Baseline.Start();
        // 10 cola and 6 crisps are three quarters of a roll cage: one cage, three minutes.
        session.Trip("07:30", ("oosterwijk", [("cola", 10), ("crisps", 6)]));
        session.PlayDay();

        Assert.Equal(At("07:27"), session.Of(EventKind.TripLoaded).Single().Time);
        Assert.Equal(At("07:30"), session.Of(EventKind.TripDeparted).Single().Time);
        Assert.Equal(16, session.Of(EventKind.TripLoaded).Single().Cases);
    }

    [Fact]
    public void OrderedGoodsArePaidOnDelivery()
    {
        var session = Baseline.Start();
        var cola = session.DueToday("oosterwijk", "cola");
        var depot = session.DepotStock("cola");
        session.Trip("07:30", ("oosterwijk", [("cola", cola)]));
        session.PlayDay();

        var payment = session.Of(EventKind.PaymentReceived).Single(e => e.Money == MoneyKind.Delivery);
        Assert.Equal(8.40m * cola, payment.Amount);
        Assert.Equal(0, session.DueToday("oosterwijk", "cola"));
        Assert.Equal(depot - cola, session.DepotStock("cola"));
        Assert.Contains(session.Of(EventKind.GoodwillChanged), e => e.Store == "oosterwijk" && e.Change > 0);
    }

    [Fact]
    public void AnEarlyVanWaitsForTheSlot()
    {
        var session = Baseline.Start();
        session.Trip("06:00", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();

        Assert.Single(session.Of(EventKind.WaitedForSlot));
        Assert.All(session.Of(EventKind.Delivered), e => Assert.True(e.Time >= At("07:30")));
    }

    [Fact]
    public void AVanAfterTheLastSlotIsRefusedAndTheGoodsGoBack()
    {
        var session = Baseline.Start();
        var due = session.Due("oosterwijk");
        var depot = session.DepotStock("cola");
        session.Trip("10:30", ("oosterwijk", due));
        session.PlayDay();

        var missed = session.Of(EventKind.SlotMissed).Single();
        var cause = session.Causes[missed.Cause];
        Assert.Equal(CauseKind.SlotMissed, cause.Kind);
        Assert.Contains(cause.Parents, p => session.Causes[p].Kind == CauseKind.NotPlanned && session.Causes[p].Variant == "afterSlot");
        Assert.Equal(due.Length, session.Of(EventKind.DeliveryRefused).Count);
        Assert.Equal(depot, session.DepotStock("cola"));
        Assert.DoesNotContain(session.Of(EventKind.PaymentReceived), e => e.Money == MoneyKind.Delivery);
        Assert.Contains(session.Of(EventKind.GoodwillChanged), e => e.Cause == missed.Cause && e.Change < 0);

        // At closing the whole order is short, put down to the missed slot.
        var shorts = session.Of(EventKind.ShortDelivered).Where(e => e.Store == "oosterwijk").ToList();
        Assert.Equal(due.Length, shorts.Count);
        Assert.All(shorts, e => Assert.Equal(missed.Cause, e.Cause));
    }

    [Fact]
    public void YesterdaysShortDeliveryExplainsTodaysEmptyShelf()
    {
        var session = Baseline.Start();
        session.PlayDay();
        session.Ok(new NextDay());
        session.PlayDay();

        // Nothing was delivered for two days, so shelves ran empty: today's order wasn't delivered either.
        var emptied = session.Of(EventKind.ShelfEmptied);
        Assert.NotEmpty(emptied);
        Assert.All(emptied, e => Assert.Contains(session.Causes[e.Cause].Kind, new[] { CauseKind.NotPlanned, CauseKind.ShortDelivered }));
        Assert.Contains(emptied, e => session.Causes[e.Cause].Kind == CauseKind.NotPlanned && session.Causes[e.Cause].Variant == "noStop");
    }

    [Fact]
    public void AnAccidentIsADelayCauseAndReachesTheControlRoom()
    {
        var session = With(s => s with { Stores = ["noordijk"], Incidents = [Accident("noordweg-4", "08:07", "09:37")] }).Start();
        session.Trip("08:00", ("noordijk", session.Due("noordijk")));
        session.Ok(new StartDay());

        // Auto-pause on incident reports is on by default: the clock stops when the control room hears of it.
        var result = session.Advance(At("12:00"));
        Assert.True(result.Paused);
        var report = session.Events.Single(e => e.Sequence == result.PausedOn);
        Assert.Equal(EventKind.IncidentReported, report.Kind);
        Assert.Equal(report.Time, session.Now);
        Assert.Equal("crash", report.Incident);

        session.RunUntilBack();
        var accident = session.Of(EventKind.DelayAccrued).Where(e => e.Incident == "crash").ToList();
        Assert.NotEmpty(accident);
        Assert.All(accident, e => Assert.False(session.Causes[e.Cause].Foreseeable));
    }

    [Fact]
    public void WithoutAutoPauseTheClockRunsOn()
    {
        var session = With(s => s with { Stores = ["noordijk"], Incidents = [Accident("noordweg-4", "08:07", "09:37")] }).Start();
        session.Ok(new SetAutoPause { Kinds = [] });
        session.Trip("08:00", ("noordijk", session.Due("noordijk")));
        session.Ok(new StartDay());

        var result = session.Advance(At("12:00"));

        Assert.False(result.Paused);
        Assert.Equal(At("12:00"), result.Time);
        Assert.Single(session.Of(EventKind.IncidentReported));
    }

    [Fact]
    public void DriversTakeABreakWhenTheRulesSaySo()
    {
        var session = Baseline.Numbers(b => b with { Staff = b.Staff with { BreakAfterHours = 0.03 } }).Start();
        session.Trip("06:00", ("oosterwijk", session.Due("oosterwijk")), ("noordijk", session.Due("noordijk")));
        session.PlayDay();

        var breaks = session.Of(EventKind.BreakTaken);
        Assert.NotEmpty(breaks);
        Assert.All(breaks, e => Assert.Equal(CauseKind.DriverBreak, session.Causes[e.Cause].Kind));
        Assert.All(breaks, e => Assert.Equal(45 * 60, e.Seconds));
    }

    [Fact]
    public void ATiredDriverUnloadsSlowly()
    {
        var rested = Baseline.Start();
        rested.Trip("07:30", ("oosterwijk", rested.Due("oosterwijk")));
        rested.PlayDay();
        var tired = Baseline.Numbers(b => b with { Staff = b.Staff with { Fatigue = b.Staff.Fatigue with { SlowAbove = -1 } } }).Start();
        tired.Trip("07:30", ("oosterwijk", tired.Due("oosterwijk")));
        tired.PlayDay();

        Assert.True(tired.Of(EventKind.Delivered)[0].Time > rested.Of(EventKind.Delivered)[0].Time);
        Assert.Contains(tired.Causes, c => c.Kind == CauseKind.DriverFatigue && c.Seconds > 0);
    }

    [Fact]
    public void ATripThatWaitsForItsVanLeavesLate()
    {
        var content = With(s => s with
        {
            Drivers = ["tom", "kevin"],
            Stores = ["oosterwijk", "noordijk"],
            Incidents = [Accident("noordweg-4", "08:07", "09:37")],
        });

        // Kevin's trip loads the van as soon as Tom's trip is planned back; the accident holds Tom up.
        for (var minute = 30; minute < 120; minute++)
        {
            var session = content.Start();
            session.Ok(new SetAutoPause { Kinds = [] });
            session.Trip("van-1", "tom", "08:00", ("noordijk", session.Due("noordijk")));
            var depart = $"{8 + (minute / 60):00}:{minute % 60:00}";
            var second = session.Trip("van-1", "kevin", depart, ("oosterwijk", session.Due("oosterwijk")));
            if (!session.Handle(new StartDay()).Accepted)
            {
                continue;
            }

            session.RunUntilBack();
            var left = session.Of(EventKind.TripDeparted).Single(e => e.Trip == second);
            Assert.True(left.Time > At(depart));
            Assert.Contains(session.Causes, c => c.Kind == CauseKind.LateDeparture && c.Trip == second && c.Seconds == left.Time - At(depart));
            return;
        }

        Assert.Fail("No departure for the second trip was accepted.");
    }

    [Fact]
    public void TheDriverChoosesAndNotesTheRoute()
    {
        var session = Baseline.Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();

        var routes = session.Of(EventKind.RouteChosen);
        Assert.Equal(2, routes.Count);
        Assert.All(routes, e => Assert.StartsWith("Tom: via", e.Text, StringComparison.Ordinal));
        Assert.Single(session.Of(EventKind.TripReturned));
        Assert.Contains(session.Of(EventKind.CostIncurred), e => e.Money == MoneyKind.Distance && e.Amount > 0);
    }
}
