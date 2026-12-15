using GemberMarket.Core.Causes;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>Orders, early and extra stock, making room, spoilage, demand and the depot (BUILD_BRIEF §6.5, §6.6, §6.9).</summary>
public sealed class StoreTests
{
    [Fact]
    public void OwnersOrderTheirTargetLessWhatTheyExpectToHave()
    {
        var session = Megamall.Start();

        // Day 1 starts with a day's forecast in stock; target 1.5 days: Fatima orders half a day of cola (20 a day).
        Assert.Equal(10, session.DueToday("oosterwijk", "cola"));

        // Gerrit over-orders by 1.3 and ignores room: 1.3 × 1.5 × 40 − 40.
        Assert.Equal(38, session.DueToday("megamall", "cola"));
    }

    [Fact]
    public void OrdersAreCappedByTheRoomUnlessTheOwnerIgnoresIt()
    {
        var roomy = Megamall.Start();
        var session = Megamall
            .Store("oosterwijk", s => s with { Room = s.Room with { Ambient = 45 } })
            .Store("megamall", s => s with { Room = s.Room with { Ambient = 80 } })
            .Start();

        // Fatima expects to hold what she has and what is due, less a day's sales; her order for tomorrow fills the
        // room and no more (each line rounds by at most half a case).
        var lines = session.Scenario.Lines;
        var held = lines.Sum(l => Math.Max(0, session.StoreStock("oosterwijk", l) + session.DueToday("oosterwijk", l) - session.Forecast("oosterwijk", l, 0)));
        var tomorrow = lines.Sum(l => session.DueTomorrow("oosterwijk", l));
        Assert.InRange(held + tomorrow, 45 - 1.5, 45 + 1.5);

        // Today's order, placed as if yesterday, was capped the same way.
        Assert.InRange(lines.Sum(l => session.StoreStock("oosterwijk", l) + session.DueToday("oosterwijk", l)), 45 - 1.5, 45 + 1.5);
        Assert.True(lines.Sum(l => roomy.StoreStock("oosterwijk", l) + roomy.DueToday("oosterwijk", l)) > 45 + 1.5);

        // Gerrit orders as if the room were endless.
        foreach (var line in lines)
        {
            Assert.Equal(roomy.DueToday("megamall", line), session.DueToday("megamall", line));
            Assert.Equal(roomy.DueTomorrow("megamall", line), session.DueTomorrow("megamall", line));
        }
    }

    [Fact]
    public void GoodsBroughtEarlyCountAgainstTomorrowsOrderAndArePaidAsTheySell()
    {
        var session = Baseline.Start();
        var stock = session.StoreStock("oosterwijk", "toilet-paper");
        var today = session.DueToday("oosterwijk", "toilet-paper");
        var tomorrow = session.DueTomorrow("oosterwijk", "toilet-paper");
        Assert.True(tomorrow > 0);
        session.Trip("07:30", ("oosterwijk", [("toilet-paper", today + tomorrow)]));
        session.PlayDay();

        var delivered = session.Of(EventKind.Delivered);
        Assert.Equal(today, delivered.Single(e => e.Text == "order").Cases);
        Assert.Equal(tomorrow, delivered.Single(e => e.Text == "early").Cases);
        Assert.Equal(12.60m * today, session.Of(EventKind.PaymentReceived).Single(e => e.Money == MoneyKind.Delivery).Amount);
        Assert.Equal(0, session.DueTomorrow("oosterwijk", "toilet-paper"));

        // The early cases are tomorrow's order, already there.
        session.Ok(new NextDay());
        Assert.Equal(0, session.DueToday("oosterwijk", "toilet-paper"));
        session.PlayDay();

        // Customers take the oldest (paid) cases first; every early case they take is paid then, at the wholesale price.
        var sold = session.Of(EventKind.DaySales).Where(e => e.Store == "oosterwijk" && e.Line == "toilet-paper").Sum(e => e.Cases);
        var paid = session.Of(EventKind.PaymentReceived).Where(e => e.Money == MoneyKind.Sales && e.Line == "toilet-paper").ToList();
        Assert.Equal(Math.Clamp(sold - stock - today, 0, tomorrow), paid.Sum(e => e.Cases));
        Assert.All(paid, e => Assert.Equal(12.60m * e.Cases, e.Amount));
    }

    [Fact]
    public void ExtraStockIsNotPaidOnDelivery()
    {
        var session = Baseline.Start();
        var today = session.DueToday("oosterwijk", "cola");
        var tomorrow = session.DueTomorrow("oosterwijk", "cola");
        session.Trip("07:30", ("oosterwijk", [("cola", today + tomorrow + 5)]));
        session.PlayDay();

        Assert.Equal(5, session.Of(EventKind.Delivered).Single(e => e.Text == "extra").Cases);
        Assert.Equal(8.40m * today, session.Of(EventKind.PaymentReceived).Single(e => e.Money == MoneyKind.Delivery).Amount);
    }

    [Fact]
    public void WhatTheStoreHasNoRoomForGoesBackOnceAndCostsNothing()
    {
        // Room for today's and tomorrow's cola and two cases more; the van brings five extra.
        var probe = Baseline.Start();
        var today = probe.DueToday("oosterwijk", "cola");
        var tomorrow = probe.DueTomorrow("oosterwijk", "cola");
        var held = probe.Scenario.Lines.Sum(l => probe.StoreStock("oosterwijk", l));
        var session = Baseline.Store("oosterwijk", s => s with { Room = s.Room with { Ambient = held + today + tomorrow + 2 } }).Start();
        Assert.Equal(today, session.DueToday("oosterwijk", "cola"));
        Assert.Equal(tomorrow, session.DueTomorrow("oosterwijk", "cola"));
        var depot = session.DepotStock("cola");
        session.Trip("07:30", ("oosterwijk", [("cola", today + tomorrow + 5)]));
        session.PlayDay();

        Assert.Equal(2, session.Of(EventKind.Delivered).Single(e => e.Text == "extra").Cases);
        var refused = session.Of(EventKind.DeliveryRefused).Single();
        Assert.Equal(3, refused.Cases);
        Assert.Equal(CauseKind.BackroomFull, session.Causes[refused.Cause].Kind);
        Assert.Equal(3, session.Of(EventKind.TripReturned).Single().Cases);
        Assert.Equal(depot - today - tomorrow - 2, session.DepotStock("cola"));

        // Today's order came whole, so the refusal is no failure of it and costs no goodwill.
        Assert.DoesNotContain(session.Of(EventKind.ShortDelivered), e => e.Store == "oosterwijk" && e.Line == "cola");
        Assert.DoesNotContain(session.Of(EventKind.GoodwillChanged), e => e.Cause == refused.Cause);
    }

    [Fact]
    public void OrderedGoodsThrowOutUnpaidStockToMakeRoom()
    {
        // Gerrit's megamall, before opening: a first drop brings cola for today, tomorrow and extra; a second drop brings
        // today's crisps and toilet paper into a backroom five cases too small, so five unpaid cases make room.
        var probe = Megamall.Start();
        var cola = probe.DueToday("megamall", "cola") + probe.DueTomorrow("megamall", "cola") + (int)Math.Floor(0.5 * probe.Forecast("megamall", "cola", 0));
        var rest = probe.Due("megamall").Where(d => d.Line != "cola").ToArray();
        var held = probe.Scenario.Lines.Sum(l => probe.StoreStock("megamall", l));
        var room = held + cola + rest.Sum(d => d.Cases) - 5;
        var session = Megamall.Store("megamall", s => s with { Room = s.Room with { Ambient = room } }).Start();
        session.Trip("06:00", ("megamall", [("cola", cola)]), ("megamall", rest));
        session.PlayDay();

        var thrown = session.Of(EventKind.StockThrownOut);
        Assert.Equal(5, thrown.Sum(e => e.Cases));
        Assert.All(thrown, e => Assert.Equal("cola", e.Line));
        Assert.All(thrown, e => Assert.Equal(CauseKind.MadeRoom, session.Causes[e.Cause].Kind));
        Assert.Empty(session.Of(EventKind.DeliveryRefused));
        Assert.Contains(session.Of(EventKind.GoodwillChanged), e => e.Cause == thrown[0].Cause && e.Change < 0);
        Assert.All(rest, d => Assert.Equal(0, session.DueToday("megamall", d.Line)));
    }

    [Fact]
    public void PaidStockIsNeverThrownOut()
    {
        var probe = Megamall.Start();
        var due = probe.Due("megamall");
        var held = probe.Scenario.Lines.Sum(l => probe.StoreStock("megamall", l));
        var session = Megamall.Store("megamall", s => s with { Room = s.Room with { Ambient = held + due.Sum(d => d.Cases) - 3 } }).Start();
        session.Trip("06:00", ("megamall", due));
        session.PlayDay();

        Assert.Empty(session.Of(EventKind.StockThrownOut));
        var refused = session.Of(EventKind.DeliveryRefused);
        Assert.Equal(3, refused.Sum(e => e.Cases));
        Assert.All(refused, e => Assert.Equal(CauseKind.BackroomFull, session.Causes[e.Cause].Kind));
        Assert.Equal(3, session.Of(EventKind.ShortDelivered).Where(e => e.Store == "megamall").Sum(e => e.Cases));
    }

    [Fact]
    public void ExpiredGoodsAreThrownAwayAtOpeningWithTheBlameWhereItBelongs()
    {
        // Milk that keeps one day: what isn't sold on day 1 spoils at day 2's opening.
        var session = With(s => s with
            {
                Lines = ["milk"],
                Stores = ["oosterwijk"],
                Fleet = [new FleetEntry { Id = "cool-1", Name = "Chilled van 1", Type = "chilled-van" }],
                DepotStock = [new LineCases { Line = "milk", Cases = 120 }],
            })
            .Line("milk", l => l with { ShelfLifeDays = 1 })
            .Store("oosterwijk", s => s with { Room = s.Room with { Chilled = 100 } })
            .Start();
        var today = session.DueToday("oosterwijk", "milk");
        var tomorrow = session.DueTomorrow("oosterwijk", "milk");
        var cap = (int)Math.Floor(0.5 * session.Forecast("oosterwijk", "milk", 0));
        session.Trip("cool-1", "tom", "07:30", ("oosterwijk", [("milk", today + tomorrow + cap)]));
        session.PlayDay();
        Assert.Equal(cap, session.Of(EventKind.Delivered).Single(e => e.Text == "extra").Cases);
        Assert.Empty(session.Of(EventKind.BatchSpoiled));

        session.Ok(new NextDay());
        session.Ok(new StartDay());
        session.RunTo("08:30");

        // In the store: the early milk is the player's to answer for but the owner doesn't hold it against them; the
        // extra milk costs goodwill; what was left of the owner's own order is the owner's.
        var spoiled = session.Of(EventKind.BatchSpoiled).Where(e => e.Store == "oosterwijk").ToList();
        var kinds = spoiled.Select(e => session.Causes[e.Cause].Kind).ToList();
        Assert.Equal(cap, spoiled.Single(e => session.Causes[e.Cause].Kind == CauseKind.OverDelivery).Cases);
        Assert.Equal(tomorrow, spoiled.Single(e => session.Causes[e.Cause].Kind == CauseKind.EarlyDelivery).Cases);
        var goodwill = session.Of(EventKind.GoodwillChanged);
        Assert.Contains(goodwill, e => e.Cause == spoiled.Single(s => session.Causes[s.Cause].Kind == CauseKind.OverDelivery).Cause && e.Change < 0);
        Assert.DoesNotContain(goodwill, e => spoiled.Any(s => s.Cause == e.Cause && session.Causes[s.Cause].Kind != CauseKind.OverDelivery));

        // Milk left at the depot spoils there, by the plan phase.
        var atDepot = session.Of(EventKind.BatchSpoiled).Single(e => e.Store.Length == 0);
        Assert.Equal(CauseKind.ShelfLife, session.Causes[atDepot.Cause].Kind);
        Assert.Equal(120 - today - tomorrow - cap, atDepot.Cases);
    }

    [Fact]
    public void DepotStockArrivesAfterItsLeadTimeAndIsPaidThen()
    {
        var session = Baseline.Start();
        var before = session.DepotStock("cola");
        session.Ok(new OrderDepotStock { Line = "cola", Cases = 50 });
        session.PlayDay();
        session.Ok(new NextDay());
        Assert.Equal(before, session.DepotStock("cola"));
        session.PlayDay();
        session.Ok(new NextDay());

        var arrived = session.Of(EventKind.DepotStockArrived).Single();
        Assert.Equal(At("04:00", day: 2), arrived.Time);
        Assert.Equal(before + 50, session.DepotStock("cola"));
        Assert.Contains(session.Of(EventKind.CostIncurred), e => e.Money == MoneyKind.DepotStock && e.Amount == 300m && e.Time == arrived.Time);
    }

    [Fact]
    public void CustomersWantTheSameWhateverThePlan()
    {
        static int Wanted(GameSession session, string store, string line) =>
            session.Of(EventKind.DaySales).Where(e => e.Store == store && e.Line == line).Sum(e => e.Cases)
            + session.Of(EventKind.LostSales).Where(e => e.Store == store && e.Line == line).Sum(e => e.Cases);

        var idle = Megamall.Start(seed: 9);
        idle.PlayDay();
        var busy = Megamall.Start(seed: 9);
        busy.Trip("07:30", ("oosterwijk", busy.Due("oosterwijk")), ("megamall", busy.Due("megamall")));
        busy.PlayDay();
        var other = Megamall.Start(seed: 10);
        other.PlayDay();

        foreach (var store in new[] { "oosterwijk", "megamall" })
        {
            foreach (var line in idle.Scenario.Lines)
            {
                Assert.Equal(Wanted(idle, store, line), Wanted(busy, store, line));
            }
        }

        Assert.NotEqual(
            idle.Scenario.Lines.Select(l => Wanted(idle, "megamall", l)).ToArray(),
            other.Scenario.Lines.Select(l => Wanted(other, "megamall", l)).ToArray());
    }

    [Fact]
    public void AnEmptyShelfCostsGoodwillByTheHourAndItsLostSalesShareItsCause()
    {
        // Two days without deliveries: the shelves run empty on the second day at the latest.
        // Small goodwill steps, and none for short deliveries, so no owner's goodwill reaches 0 and stops moving.
        var session = Baseline.Numbers(b => b with { Goodwill = b.Goodwill with { EmptyShelfPerHour = 0.1, ShortPerCase = 0 } }).Start();
        session.PlayDay();
        session.Ok(new NextDay());
        session.PlayDay();

        var emptied = session.Of(EventKind.ShelfEmptied);
        Assert.NotEmpty(emptied);
        foreach (var empty in emptied)
        {
            var lost = session.Of(EventKind.LostSales).Single(e => e.Cause == empty.Cause);
            Assert.True(lost.Cases > 0);
            var factor = empty.Store switch
            {
                "oosterwijk" => 2.0, // Fatima, a complainer
                "noordijk" => 0.5, // Jan, easy-going
                _ => 1.0,
            };
            var change = session.Of(EventKind.GoodwillChanged).Single(e => e.Cause == empty.Cause);
            Assert.Equal(-0.1 * lost.Seconds / 3600.0 * factor, change.Change, 6);
        }
    }
}
