using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;
using static GemberFit.test.TestHelpers.WeatherFixtures;

namespace GemberFit.test.Commands;

/// <summary>MakePlan, SaveEvents, GetPlan and FetchForecast over the ports, at noon on <see cref="PlanFixtures.Monday"/>.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class PlanCommands_specs
{
    private readonly InMemoryPlanStore plans = new InMemoryPlanStore();
    private readonly InMemoryEventStore events = new InMemoryEventStore();
    private readonly InMemoryDailyMetricsStore metrics = new InMemoryDailyMetricsStore();
    private readonly InMemoryProfileStore profiles = new InMemoryProfileStore();
    private readonly InMemoryForecastStore forecasts = new InMemoryForecastStore();
    private readonly FakeForecastSource source = new FakeForecastSource();

    [Test]
    public async Task the_plan_follows_the_stored_forecast()
    {
        await forecasts.SaveAsync(DeBilt(At(Monday, 11)));

        var plan = await AtNoon(() => NewMakePlan().HandleAsync(MakePlan.OnRequest));

        plan.Value.Should().BeEquivalentTo(new { Kind = PlanKind.Outdoor, Weather = "Droog de hele dag · 6°C" });
    }

    [TestCase(0, 0)]
    [TestCase(5, 5)]
    public async Task the_strength_target_comes_from_the_profile(int perWeek, int target)
    {
        await profiles.SaveAsync(new Profile { Age = 40, StrengthPerWeek = perWeek });

        var plan = await AtNoon(() => NewMakePlan().HandleAsync(MakePlan.OnRequest));

        plan.Value.Week.StrengthTarget.Should().Be(target);
    }

    [Test]
    public async Task without_a_profile_the_strength_target_is_3()
    {
        var plan = await AtNoon(() => NewMakePlan().HandleAsync(MakePlan.OnRequest));

        plan.Value.Week.StrengthTarget.Should().Be(3);
    }

    [Test]
    public async Task a_fetched_forecast_is_stored_and_the_plan_follows_it()
    {
        source.Answer = DeBilt(At(Monday, 12));

        var fetched = await AtNoon(() => NewFetchForecast().HandleAsync(FetchForecast.Hourly));

        fetched.IsValid.Should().BeTrue();
        (await forecasts.GetAsync()).Should().BeSameAs(fetched.Value);
        (await plans.GetAsync(Monday)).Value.Kind.Should().Be(PlanKind.Outdoor);
    }

    [Test]
    public async Task a_failed_fetch_keeps_the_stored_forecast_and_the_plan()
    {
        var stored = DeBilt(At(Monday, 11));
        await forecasts.SaveAsync(stored);
        source.Answer = Result.WithMessages<Forecast>(ValidationMessage.Error("Open-Meteo answered 503 Service Unavailable."));

        var fetched = await AtNoon(() => NewFetchForecast().HandleAsync(FetchForecast.Hourly));

        fetched.IsValid.Should().BeFalse();
        (await forecasts.GetAsync()).Should().BeSameAs(stored);
        plans.Saves.Should().Be(0);
    }

    [Test]
    public async Task fetching_the_same_forecast_an_hour_later_stores_no_new_plan()
    {
        source.Answer = DeBilt(At(Monday, 11));
        await AtNoon(() => NewFetchForecast().HandleAsync(FetchForecast.Hourly));

        source.Answer = DeBilt(At(Monday, 12));
        await AtNoon(() => NewFetchForecast().HandleAsync(FetchForecast.Hourly));

        forecasts.Saves.Should().Be(2, "the time of fetching is kept, for the 6-hour rule");
        plans.Saves.Should().Be(1);
    }

    [Test]
    public async Task making_the_plan_stores_today_s_first_version()
    {
        await metrics.ReplaceAllAsync(Ready(Monday, 80));

        var plan = await AtNoon(() => NewMakePlan().HandleAsync(MakePlan.OnRequest));

        plan.IsValid.Should().BeTrue();
        plan.Value.Should().BeEquivalentTo(new { Date = Monday, Version = 1, Readiness = 80 });
        (await plans.GetAsync(Monday)).Value.Should().BeSameAs(plan.Value);
    }

    [Test]
    public async Task the_plan_uses_the_equipment_in_the_profile()
    {
        await profiles.SaveAsync(new Profile { Age = 40, HasBand = true, HasDoorAnchor = true, HasMat = true });

        var plan = await AtNoon(() => NewMakePlan().HandleAsync(MakePlan.OnRequest));

        plan.Value.Session.Items.Select(item => item.Exercise.Id).Should().Contain("pull-band-row-light");
        plan.Value.Session.Items.Single(item => item.Exercise.Id == "hinge-bridge").Exercise.Where.Should().Be("Op de mat");
    }

    [Test]
    public async Task making_it_again_over_the_same_data_stores_nothing()
    {
        await AtNoon(() => NewMakePlan().HandleAsync(MakePlan.OnRequest));

        var again = await AtNoon(() => NewMakePlan().HandleAsync(MakePlan.OnRequest));

        again.Value.Version.Should().Be(1);
        plans.Saves.Should().Be(1);
    }

    [Test]
    public async Task saving_events_stores_them_stamped_and_makes_the_plan_again()
    {
        var log = Played(Monday, 10, exercises: Did("core-wall-plank", 20, 4));
        var fine = new FeelFine { Id = "fine-1", At = At(Monday, 8) };

        var receipt = await AtNoon(() => NewSaveEvents().HandleAsync(new SaveEvents { Sessions = [log], FeelFines = [fine] }));

        receipt.IsValid.Should().BeTrue();
        receipt.Value.Should().Be(new EventsReceipt { Sessions = 1, FeelFines = 1, PlanVersion = 1 });
        events.Events.Sessions.Single().ReceivedOn.Should().Be(At(Monday, 12));
        events.Events.FeelFines.Single().ReceivedOn.Should().Be(At(Monday, 12));
        (await plans.GetAsync(Monday)).Value.Done.Should().BeTrue();
    }

    [Test]
    public async Task a_resend_stores_each_event_once()
    {
        var command = new SaveEvents { Sessions = [Played(Monday, 10)] };

        await AtNoon(() => NewSaveEvents().HandleAsync(command));
        var again = await AtNoon(() => NewSaveEvents().HandleAsync(command));

        again.IsValid.Should().BeTrue();
        events.Events.Sessions.Should().ContainSingle();
    }

    [Test]
    public async Task the_same_id_twice_in_a_batch_keeps_the_last()
    {
        var first = Played(Monday, 10);
        var second = first with { PlannedMinutes = 12 };

        await AtNoon(() => NewSaveEvents().HandleAsync(new SaveEvents { Sessions = [first, second] }));

        events.Events.Sessions.Single().PlannedMinutes.Should().Be(12);
    }

    [Test]
    public async Task an_invalid_event_refuses_the_whole_batch()
    {
        var command = new SaveEvents { Sessions = [Played(Monday, 10)], FeelFines = [new FeelFine { Id = "fine-1" }] };

        var receipt = await AtNoon(() => NewSaveEvents().HandleAsync(command));

        receipt.IsValid.Should().BeFalse();
        events.Saves.Should().Be(0);
        plans.Saves.Should().Be(0);
    }

    [Test]
    public async Task more_than_500_events_are_refused()
    {
        var fines = Enumerable.Range(0, 501).Select(index => new FeelFine { Id = $"fine-{index}", At = At(Monday, 8) }).ToArray();

        var receipt = await AtNoon(() => NewSaveEvents().HandleAsync(new SaveEvents { FeelFines = fines }));

        receipt.IsValid.Should().BeFalse();
    }

    [Test]
    public async Task missing_lists_and_stop_are_stored_empty()
    {
        var log = Played(Monday, 10) with { Exercises = null, Stop = null };

        var receipt = await AtNoon(() => NewSaveEvents().HandleAsync(new SaveEvents { Sessions = [log] }));

        receipt.IsValid.Should().BeTrue();
        var stored = events.Events.Sessions.Single();
        stored.Exercises.Should().BeEmpty();
        stored.Stop.Should().Be(SessionStop.None);
    }

    [Test]
    public async Task an_empty_batch_stores_nothing()
    {
        var receipt = await AtNoon(() => NewSaveEvents().HandleAsync(new SaveEvents()));

        receipt.Value.Should().Be(new EventsReceipt());
        events.Saves.Should().Be(0);
    }

    [Test]
    public async Task getting_the_plan_makes_it_when_there_is_none()
    {
        var plan = await AtNoon(() => NewGetPlan().HandleAsync(GetPlan.Today));

        plan.Value.Should().BeEquivalentTo(new { Date = Monday, Version = 1 });
        plans.Saves.Should().Be(1);
    }

    [Test]
    public async Task getting_the_plan_returns_the_stored_one()
    {
        var stored = Make(new PlanningHistory { Today = Monday }) with { Version = 7 };
        await plans.SaveAsync(stored);

        var plan = await AtNoon(() => NewGetPlan().HandleAsync(GetPlan.Today));

        plan.Value.Should().BeSameAs(stored);
    }

    private static async Task<T> AtNoon<T>(Func<Task<T>> work)
    {
        using (Clock.SetTimeForCurrentContext(() => At(Monday, 12).UtcDateTime))
        {
            return await work();
        }
    }

    private MakePlanHandler NewMakePlan()
        => new MakePlanHandler(plans, events, metrics, profiles, forecasts, Library, Numbers, Settings, NullLogger<MakePlanHandler>.Instance);

    private FetchForecastHandler NewFetchForecast()
        => new FetchForecastHandler(source, forecasts, NewMakePlan(), NullLogger<FetchForecastHandler>.Instance);

    private SaveEventsHandler NewSaveEvents() => new SaveEventsHandler(events, NewMakePlan(), NullLogger<SaveEventsHandler>.Instance);

    private GetPlanHandler NewGetPlan() => new GetPlanHandler(plans, NewMakePlan(), Settings);
}
