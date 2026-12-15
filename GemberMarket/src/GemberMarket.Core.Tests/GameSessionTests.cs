using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>The clock, the phases and the plan commands with their rejections (BUILD_BRIEF §5.2, §5.3, §6.1).</summary>
public sealed class GameSessionTests
{
    [Fact]
    public void AScenarioStartsInDayOnesPlanPhaseWithTheOrdersKnown()
    {
        var session = Baseline.Start();

        Assert.Equal(DayPhase.Plan, session.Phase);
        Assert.Equal(At("05:00"), session.Now);
        Assert.Equal(0, session.Day);
        Assert.Equal(10000m, session.Balance);
        Assert.True(session.DueToday("oosterwijk", "cola") > 0);
        Assert.True(session.DueTomorrow("oosterwijk", "cola") > 0);
        // An order per store and line for today, as if placed yesterday, and one for tomorrow.
        var orders = Enumerable.Repeat(EventKind.OrderPlaced, 2 * 3).ToList();
        Assert.Equal([EventKind.ScenarioStarted, .. orders, EventKind.DayStarted, .. orders], session.Events.Select(e => e.Kind));
    }

    [Fact]
    public void TheClockStandsStillWhilePlanning()
    {
        var session = Baseline.Start();

        var result = session.Advance(At("12:00"));

        Assert.Equal(At("05:00"), result.Time);
        Assert.False(result.Paused);
    }

    [Fact]
    public void ThePlanCantChangeOnceTheDayRuns()
    {
        var session = Baseline.Start();
        session.Ok(new StartDay());

        Assert.Equal(DayPhase.Running, session.Phase);
        Assert.Equal([RejectReason.WrongPhase], session.Refused(new CreateTrip { Vehicle = "van-1", Driver = "tom", Depart = ClockTime.Parse("08:00") }));
        Assert.Equal([RejectReason.WrongPhase], session.Refused(new StartDay()));
    }

    [Fact]
    public void ARefusalNamesEveryReason()
    {
        var session = Baseline.Start();

        var reasons = session.Refused(new CreateTrip { Vehicle = "bike", Driver = "nobody", Depart = ClockTime.Parse("04:00") });

        Assert.Equal([RejectReason.UnknownVehicle, RejectReason.UnknownDriver, RejectReason.DepartureOutsideDay], reasons);
    }

    [Fact]
    public void AVanMayNotEnterTheZeroEmissionCentre()
    {
        var session = With(s => s with { Stores = ["centrum", "oosterwijk"] }).Start();
        var trip = session.Trip("07:00");

        Assert.Equal([RejectReason.NoRoute], session.Refused(new AddStop { Trip = trip, Store = "centrum", Index = 0 }));
        session.Ok(new AddStop { Trip = trip, Store = "oosterwijk", Index = 0 });
    }

    [Fact]
    public void AnEVanMayEnterTheCentre()
    {
        var session = With(s => s with { Stores = ["centrum"], Fleet = [new FleetEntry { Id = "e-1", Name = "E-van 1", Type = "e-van" }] }).Start();

        session.Trip("e-1", "tom", "07:00", ("centrum", session.Due("centrum")));
    }

    [Fact]
    public void ALoadMustSuitTheVehiclesTemperatureClass()
    {
        var session = With(s => s with { Lines = ["cola", "milk"], DepotStock = [s.DepotStock[0], new LineCases { Line = "milk", Cases = 50 }] }).Start();
        var trip = session.Trip("07:30", ("oosterwijk", []));

        Assert.Equal([RejectReason.WrongTemperatureClass], session.Refused(new SetLoad { Trip = trip, Stop = 0, Line = "milk", Cases = 5 }));
    }

    [Fact]
    public void ALoadMustFitTheVehicle()
    {
        var session = Baseline.Start();
        var trip = session.Trip("07:30", ("oosterwijk", []), ("megamall", []));

        // A van holds 8 roll cages: 160 cases of cola; each stop rounds up on its own.
        session.Ok(new SetLoad { Trip = trip, Stop = 1, Line = "toilet-paper", Cases = session.DueToday("megamall", "toilet-paper") });
        var reasons = session.Refused(new SetLoad { Trip = trip, Stop = 0, Line = "cola", Cases = 161 });

        Assert.Contains(RejectReason.ExceedsCapacity, reasons);
    }

    [Fact]
    public void ALoadMustBeAtTheDepot()
    {
        var session = With(s => s with { DepotStock = [new LineCases { Line = "cola", Cases = 4 }] }).Start();
        var trip = session.Trip("07:30", ("oosterwijk", []));

        Assert.Equal([RejectReason.DepotStockTooLow], session.Refused(new SetLoad { Trip = trip, Stop = 0, Line = "cola", Cases = 5 }));
        session.Ok(new SetLoad { Trip = trip, Stop = 0, Line = "cola", Cases = 4 });
    }

    [Fact]
    public void ExtraStockIsCappedAtHalfADaysForecast()
    {
        var session = Baseline.Start();
        var trip = session.Trip("07:30", ("oosterwijk", []));
        var cap = (int)Math.Floor(0.5 * session.Forecast("oosterwijk", "cola", 0));
        var most = session.DueToday("oosterwijk", "cola") + session.DueTomorrow("oosterwijk", "cola") + cap;

        Assert.Equal([RejectReason.ExceedsExtraStockCap], session.Refused(new SetLoad { Trip = trip, Stop = 0, Line = "cola", Cases = most + 1 }));
        session.Ok(new SetLoad { Trip = trip, Stop = 0, Line = "cola", Cases = most });
    }

    [Fact]
    public void StartDayNamesEveryProblemInThePlanAtOnce()
    {
        var session = With(s => s with
        {
            Fleet = [.. s.Fleet, new FleetEntry { Id = "van-2", Name = "Van 2", Type = "van" }],
            Drivers = ["tom", "kevin"],
        }).Start();
        session.Trip("van-1", "tom", "05:00", ("oosterwijk", session.Due("oosterwijk")));
        session.Trip("van-2", "kevin", "09:00");

        var reasons = session.Refused(new StartDay());

        Assert.Equal([RejectReason.DepartureOutsideDay, RejectReason.TripHasNoStops], reasons.Order());
        Assert.Equal(DayPhase.Plan, session.Phase);
    }

    [Fact]
    public void AVehicleCantLoadBeforeItsLastTripIsBack()
    {
        var session = With(s => s with { Drivers = ["tom", "kevin"] }).Start();
        session.Trip("van-1", "tom", "07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.Trip("van-1", "kevin", "07:35", ("megamall", session.Due("megamall")));

        Assert.Equal([RejectReason.VehicleBusy], session.Refused(new StartDay()));
    }

    [Fact]
    public void ADriverMayDriveOnlySoManyHours()
    {
        var session = Baseline.Numbers(b => b with { Staff = b.Staff with { MaxDrivingHours = 0.05 } }).Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));

        Assert.Equal([RejectReason.ExceedsDrivingTime], session.Refused(new StartDay()));
    }

    [Fact]
    public void TheDayEndsOnlyWhenEveryTripIsBack()
    {
        var session = Baseline.Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.Ok(new StartDay());
        session.RunTo("07:31");

        Assert.Equal([RejectReason.TripsStillOut], session.Refused(new EndDay()));
        session.RunUntilBack();
        session.Ok(new EndDay());
        Assert.Equal(DayPhase.Review, session.Phase);
        Assert.Equal(At("22:00"), session.Now);
    }

    [Fact]
    public void OnceTheTripsAreBackTheClockStopsAtTheDaysEnd()
    {
        var session = Baseline.Start();
        session.Ok(new StartDay());

        Assert.Equal(At("22:00"), session.Advance(At("23:30")).Time);
    }

    [Fact]
    public void TheScenarioEndsAfterItsLastReview()
    {
        var session = Baseline.Start();
        for (var day = 0; day < 3; day++)
        {
            session.PlayDay();
            session.Ok(new NextDay());
        }

        Assert.Equal(DayPhase.Ended, session.Phase);
        Assert.Equal(3, session.Reviews.Count);
        Assert.Equal(EventKind.ScenarioEnded, session.Events[^1].Kind);
    }

    [Fact]
    public void DeletedTripsAreLeftOut()
    {
        var session = Baseline.Start();
        var trip = session.Trip("07:30");
        session.Ok(new DeleteTrip { Trip = trip });

        Assert.Equal([RejectReason.UnknownTrip], session.Refused(new AddStop { Trip = trip, Store = "oosterwijk", Index = 0 }));
        session.Ok(new StartDay());
    }
}
