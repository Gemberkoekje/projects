using GemberMarket.Core.Bots;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Game;
using GemberMarket.Core.Text;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>The planning screen's view of the day (S3): what it shows, and that taking it changes nothing.</summary>
public sealed class PlanViewTests
{
    [Fact]
    public void AFreshDayShowsTheStoresFleetAndDepotWithNoTripsOrProblems()
    {
        var session = Baseline.Start();

        var view = session.ViewPlan();

        Assert.Equal(DayPhase.Plan, view.Phase);
        Assert.Equal(Weekday.Monday, view.Weekday);
        Assert.Empty(view.Trips);
        Assert.Empty(view.Problems);
        Assert.Equal(["oosterwijk", "noordijk"], view.Stores.Select(s => s.Id));
        Assert.Equal(["van-1"], view.Vehicles.Select(v => v.Id));
        Assert.Equal(["tom"], view.Drivers.Select(d => d.Id));
        Assert.Equal([90, 54, 30], view.Depot.Select(d => d.Stock));
        Assert.All(view.Depot, d => Assert.Equal(0, d.Planned));
        var noordijk = view.Stores[1];
        Assert.Equal(session.DueToday("noordijk", "cola"), noordijk.Lines[0].DueToday);
        Assert.Equal(session.DueTomorrow("noordijk", "cola"), noordijk.Lines[0].DueTomorrow);
        Assert.Equal(session.StoreStock("noordijk", "cola"), noordijk.Lines[0].Stock);
    }

    [Fact]
    public void ThePlanPhaseEstimateIsWhatStartDayCommits()
    {
        var session = Baseline.Start();
        NaiveBot.Plan(session, []);

        var before = session.ViewPlan();
        session.Ok(new StartDay());
        var after = session.ViewPlan();

        var planned = Assert.Single(before.Trips);
        var committed = Assert.Single(after.Trips);
        Assert.True(planned.Estimated);
        Assert.Empty(before.Problems);
        Assert.Equal(planned.LoadStart, committed.LoadStart);
        Assert.Equal(planned.Return, committed.Return);
        Assert.Equal(planned.Km, committed.Km, 6);
        Assert.Equal(planned.Stops.Select(s => (s.Arrival, s.Done, s.AfterSlot)), committed.Stops.Select(s => (s.Arrival, s.Done, s.AfterSlot)));
        Assert.Equal(["oosterwijk", "noordijk"], planned.Stops.Select(s => s.Store));
        Assert.True(planned.Stops.All(s => s.HasSlot && s.Done > s.Arrival));
        Assert.Equal(planned.Stops.Sum(s => s.Loads.Sum(l => l.Cases)), before.Depot.Sum(d => d.Planned));
    }

    [Fact]
    public void ProblemsListWhatStartDayWouldRefuse()
    {
        var session = Baseline.Start();
        session.Ok(new CreateTrip { Vehicle = "van-1", Driver = "tom", Depart = ClockTime.Parse("07:00") });
        session.Trip("05:00", ("oosterwijk", session.Due("oosterwijk")));

        var view = session.ViewPlan();

        var reasons = session.Handle(new StartDay()).Rejections;
        Assert.Equal(reasons, view.Problems);
        Assert.Contains(view.Problems, p => p.Reason == RejectReason.TripHasNoStops);
        Assert.Contains(view.Problems, p => p.Reason == RejectReason.DepartureOutsideDay);
        Assert.False(view.Trips[0].Estimated);
        Assert.True(view.Trips[1].Estimated);
        Assert.True(view.Trips[1].LoadStart < view.PlanTime);
    }

    [Fact]
    public void ATripWithoutStopsHasNoEstimateButBracketsItsLoading()
    {
        var session = Baseline.Start();
        session.Ok(new CreateTrip { Vehicle = "van-1", Driver = "tom", Depart = ClockTime.Parse("07:00") });

        var trip = Assert.Single(session.ViewPlan().Trips);

        Assert.False(trip.Estimated);
        Assert.Equal(At("07:00"), trip.Depart);
        Assert.Equal(trip.Depart, trip.LoadStart);
        Assert.Equal(trip.Depart, trip.Return);
        Assert.Equal(TripStatus.Planned, trip.Status);
    }

    [Fact]
    public void WhileTheDayRunsTheViewFollowsTheTrip()
    {
        var session = Baseline.Start();
        NaiveBot.Plan(session, []);
        session.Ok(new StartDay());

        var trip = Assert.Single(session.ViewPlan().Trips);
        for (var guard = 0; trip.Stops[0].Arrived < 0; guard++)
        {
            Assert.True(guard < 2000, "the van never reached its first stop");
            session.Advance(session.Now + 30);
            trip = Assert.Single(session.ViewPlan().Trips);
        }

        Assert.Empty(session.ViewPlan().Problems);
        Assert.True(trip.Departed > trip.LoadStarted && trip.LoadStarted > 0);
        Assert.Equal(-1, trip.Returned);
        Assert.Contains(trip.Status, new[] { TripStatus.WaitingForSlot, TripStatus.Unloading });
        Assert.Equal(StopState.Pending, trip.Stops[0].State);

        session.RunUntilBack();
        trip = Assert.Single(session.ViewPlan().Trips);
        Assert.Equal(TripStatus.Back, trip.Status);
        Assert.True(trip.Returned > trip.Departed);
        Assert.All(trip.Stops, s => Assert.Equal(StopState.Delivered, s.State));
        Assert.All(trip.Stops, s => Assert.True(s.UnloadEnd > s.UnloadStart && s.UnloadStart >= s.Arrived));
    }

    [Fact]
    public void TakingTheViewChangesNothing()
    {
        var plain = Baseline.Start(seed: 3);
        NaiveBot.Play(plain);

        var watched = Baseline.Start(seed: 3);
        var refused = new List<Rejection>();
        while (watched.Phase != DayPhase.Ended)
        {
            watched.ViewPlan();
            switch (watched.Phase)
            {
                case DayPhase.Plan:
                    NaiveBot.Plan(watched, refused);
                    watched.ViewPlan();
                    watched.Ok(new StartDay());
                    break;
                case DayPhase.Running:
                    while (!watched.AllTripsBack)
                    {
                        watched.Advance(watched.Now + 600);
                        watched.ViewPlan();
                    }

                    watched.Ok(new EndDay());
                    break;
                default:
                    watched.Ok(new NextDay());
                    break;
            }
        }

        Assert.Empty(refused);
        Assert.Equal(plain.LogHash(), watched.LogHash());
    }

    [Fact]
    public void EveryUiTextKeyIsInTheContent()
    {
        var texts = TestGame.Content.UiTexts.Templates;

        Assert.All(UiTextKeys.All, key => Assert.True(texts.ContainsKey(key), $"text/ui.json has no '{key}'"));
        Assert.Contains("status.waitingForSlot", UiTextKeys.All);
        Assert.Contains("log.tripDeparted", UiTextKeys.All);
    }
}
