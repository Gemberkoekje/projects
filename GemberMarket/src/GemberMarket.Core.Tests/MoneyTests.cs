using GemberMarket.Core.Bots;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;
using GemberMarket.Core.Events;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>Wages, day rates, holding, fatigue and the balance (BUILD_BRIEF §6.10, §6.12).</summary>
public sealed class MoneyTests
{
    [Fact]
    public void AShortShiftIsPaidTheGuaranteedHours()
    {
        var session = Baseline.Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();

        var wages = session.Of(EventKind.CostIncurred).Single(e => e.Money == MoneyKind.Wages);
        Assert.Equal("tom", wages.Driver);
        Assert.InRange(wages.Seconds, 1, 8 * 3600);
        Assert.Equal(8 * 22.00m, wages.Amount);
    }

    [Fact]
    public void HoursOverTheGuaranteeArePaidAtTheOvertimeFactor()
    {
        var session = Baseline.Numbers(b => b with { Staff = b.Staff with { GuaranteedHours = 0.25 } }).Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();

        var wages = session.Of(EventKind.CostIncurred).Single(e => e.Money == MoneyKind.Wages);
        var hours = wages.Seconds / 3600.0;
        Assert.True(hours > 0.25);
        Assert.Equal(Math.Round(22.00m * ((decimal)hours + (0.5m * (decimal)(hours - 0.25))), 2), wages.Amount);
    }

    [Fact]
    public void EveryVehiclePaysItsDayRateButOnlyDriversWhoWorkedArePaid()
    {
        var session = With(s => s with
        {
            Drivers = ["tom", "kevin"],
            Fleet = [.. s.Fleet, new FleetEntry { Id = "cool-1", Name = "Chilled van 1", Type = "chilled-van" }],
        }).Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();

        var costs = session.Of(EventKind.CostIncurred);
        Assert.Equal([("van-1", 60.00m), ("cool-1", 80.00m)], costs.Where(e => e.Money == MoneyKind.DayRate).Select(e => (e.Vehicle, e.Amount)));
        Assert.Equal(["tom"], costs.Where(e => e.Money == MoneyKind.Wages).Select(e => e.Driver));
    }

    [Fact]
    public void DepotStockCostsHoldingEveryNight()
    {
        var session = Baseline.Start();
        var cases = session.Scenario.Lines.Sum(session.DepotStock);
        session.PlayDay();

        var holding = session.Of(EventKind.CostIncurred).Single(e => e.Money == MoneyKind.Holding);
        Assert.Equal(cases, holding.Cases);
        Assert.Equal(0.05m * cases, holding.Amount);
    }

    [Fact]
    public void EarlyStartsTireADriverMoreOnTheSecondDayRunningAndANormalDayRestsThem()
    {
        var session = Baseline.Start();
        session.Trip("05:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();
        Assert.Equal(15, session.Fatigue("tom"));

        session.Ok(new NextDay());
        session.Trip("05:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();
        Assert.Equal(15 + 25, session.Fatigue("tom"));

        session.Ok(new NextDay());
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();
        Assert.Equal(40 - 10, session.Fatigue("tom"));
        Assert.Equal([15.0, 25.0, -10.0], session.Of(EventKind.FatigueChanged).Select(e => e.Change));
        Assert.Equal([15.0, 25.0, -10.0], session.Reviews.Select(r => r.Drivers.Single().FatigueChange));
    }

    [Fact]
    public void ADayOffRestsADriverMost()
    {
        var session = Baseline.Numbers(b => b with { Staff = b.Staff with { Fatigue = b.Staff.Fatigue with { EarlyStart = 50 } } }).Start();
        session.Trip("05:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();
        session.Ok(new NextDay());
        session.PlayDay();

        Assert.Equal(50 - 35, session.Fatigue("tom"));
    }

    [Fact]
    public void ALongShiftTiresByTheHourOver()
    {
        var session = Baseline.Numbers(b => b with { Staff = b.Staff with { Fatigue = b.Staff.Fatigue with { LongShiftAfterHours = 0.1 } } }).Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.PlayDay();

        var hours = session.Of(EventKind.CostIncurred).Single(e => e.Money == MoneyKind.Wages).Seconds / 3600.0;
        Assert.Equal(8 * (hours - 0.1), session.Fatigue("tom"), 9);
    }

    [Fact]
    public void TheBalanceIsTheStartPlusEveryPaymentLessEveryCostAndTheReviewsAddUp()
    {
        var session = Baseline.Start(seed: 3);
        Assert.Empty(NaiveBot.Play(session));

        var income = session.Of(EventKind.PaymentReceived).Sum(e => e.Amount);
        var costs = session.Of(EventKind.CostIncurred).Sum(e => e.Amount);
        Assert.Equal(10000.00m + income - costs, session.Balance);
        Assert.Contains(session.Of(EventKind.CostIncurred), e => e.Money == MoneyKind.DepotStock);

        // Each review covers its day and the night before it, so together they hold every payment and cost.
        foreach (var review in session.Reviews)
        {
            Assert.Equal(review.ClosingBalance - review.OpeningBalance, review.Income.Sum(l => l.Amount) - review.Costs.Sum(l => l.Amount));
        }

        Assert.Equal(session.Balance - 10000.00m, session.Reviews.Sum(r => r.ClosingBalance - r.OpeningBalance));
    }
}
