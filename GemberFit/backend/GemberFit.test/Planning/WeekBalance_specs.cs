using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;
using static GemberFit.test.TestHelpers.WeatherFixtures;

namespace GemberFit.test.Planning;

/// <summary>Outdoors, the weather and the week balance (PLAN.md D53–D58), in the De Bilt week of 7 December 2026.</summary>
public sealed class WeekBalance_specs
{
    private const WeekDayKind S = WeekDayKind.Strength;

    private const WeekDayKind W = WeekDayKind.Walk;

    private static readonly DateOnly Sunday = Monday.AddDays(-1);

    private static readonly DateOnly Wednesday = Monday.AddDays(2);

    private static readonly DateOnly Thursday = Monday.AddDays(3);

    /// <summary>At 09:00 on a day, with the De Bilt forecast fetched an hour before and readiness 58.</summary>
    private static PlanningHistory Morning(DateOnly today, params SessionLog[] sessions) => new PlanningHistory
    {
        Today = today,
        Now = At(today, 9),
        Metrics = Ready(today, 58),
        Forecast = DeBilt(At(today, 8)),
        Sessions = sessions,
    };

    [Test]
    public void on_the_dry_monday_of_the_de_bilt_week_today_is_an_18_minute_walk()
    {
        var plan = Make(Morning(Monday));

        plan.Should().BeEquivalentTo(new
        {
            Kind = PlanKind.Outdoor,
            TargetMinutes = 18,
            Headline = "Gewone training",
            Weather = "Droog de hele dag · 6°C",
            PlannerVersion = 2,
        });
        plan.Walk.Should().BeEquivalentTo(new { Variant = SessionVariant.Walk, Minutes = 18 }, "20 minutes times 0.9");
        plan.LighterWalk.Should().BeEquivalentTo(new { Variant = SessionVariant.LighterWalk, Minutes = 10 });
        plan.Session.Minutes.Should().Be(10, "the indoor session stays as the other choice");
        plan.Lighter.Variant.Should().Be(SessionVariant.Lighter);
    }

    [Test]
    public void the_week_shows_the_de_bilt_layout_with_its_sun_and_drops()
    {
        var week = Make(Morning(Monday)).Week;

        week.Should().BeEquivalentTo(new { StrengthTarget = 3, StrengthDone = 0 });
        week.Days.Select(day => day.Date).Should().Equal(Enumerable.Range(0, 7).Select(Monday.AddDays));
        week.Days.Select(day => day.Kind).Should().Equal(W, W, S, S, W, W, S);
        week.Days.Select(day => day.Weather).Should().Equal(
            DayWeather.Dry, DayWeather.Dry, DayWeather.Wet, DayWeather.Wet, DayWeather.Dry, DayWeather.Dry, DayWeather.Wet);
        week.Days.Should().AllSatisfy(day => day.Done.Should().BeFalse());
    }

    [Test]
    public void on_the_wet_wednesday_the_proposal_is_indoor_with_the_walk_as_the_other_choice()
    {
        var plan = Make(Morning(Wednesday, Played(Monday, 18, SessionVariant.Walk), Played(Monday.AddDays(1), 18, SessionVariant.Walk)));

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Indoor, TargetMinutes = 10, Weather = "Regen de hele dag · 9°C" });
        plan.Walk.Minutes.Should().Be(16, "the median of the two walks, 18, times 0.9");
        plan.Week.Days.Select(day => (day.Kind, day.Done)).Should().Equal(
            (W, true), (W, true), (S, false), (S, false), (W, false), (W, false), (S, false));
        plan.Week.Days.Take(2).Should().AllSatisfy(day => day.Weather.Should().Be(DayWeather.None), "days that are over have no weather");
    }

    [Test]
    public void without_a_forecast_every_day_is_strength_without_weather()
    {
        var plan = Make(Morning(Monday) with { Forecast = Forecast.None });

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Indoor, TargetMinutes = 10, Weather = string.Empty });
        plan.Walk.Minutes.Should().Be(18, "the walk is still offered");
        plan.Week.Days.Should().AllSatisfy(day => day.Should().BeEquivalentTo(new { Kind = S, Weather = DayWeather.None }));
    }

    [Test]
    public void a_forecast_older_than_6_hours_counts_as_none()
    {
        var plan = Make(Morning(Monday) with { Forecast = DeBilt(At(Monday, 2, 59)) });

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Indoor, Weather = string.Empty });
    }

    [Test]
    public void a_dry_week_puts_strength_on_wednesday_friday_and_sunday()
    {
        var plan = Make(Morning(Monday) with { Forecast = DryWeek(At(Monday, 8)) });

        plan.Week.Days.Select(day => day.Kind).Should().Equal(W, W, S, W, S, W, S);
    }

    [Test]
    public void once_today_s_dry_stretch_is_too_short_for_the_walk_today_is_strength()
    {
        var plan = Make(Morning(Monday) with { Now = At(Monday, 19, 50), Forecast = DeBilt(At(Monday, 19)) });

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Indoor, Weather = "Droog de hele dag · 6°C" });
        plan.Week.Days[0].Should().BeEquivalentTo(new { Kind = S, Weather = DayWeather.Dry });
    }

    [Test]
    public void any_logged_indoor_session_counts_toward_the_strength_target()
    {
        var stopped = Played(Monday, 10, outcome: SessionOutcome.Stopped) with { Stop = new SessionStop { Reason = StopReason.Breath } };
        var history = Morning(Thursday, stopped, Played(Monday.AddDays(1), 10, SessionVariant.Lighter)) with { Forecast = DryWeek(At(Thursday, 8)) };

        var week = Make(history).Week;

        week.StrengthDone.Should().Be(2);
        week.Days.Select(day => day.Kind).Should().Equal(S, S, WeekDayKind.None, W, W, W, S);
    }

    [Test]
    public void with_no_strength_sessions_asked_only_wet_days_are_strength()
    {
        var plan = Make(Morning(Monday) with { StrengthPerWeek = 0 });

        plan.Week.Days.Select(day => day.Kind).Should().Equal(W, W, S, S, W, W, S);
        Make(Morning(Monday) with { StrengthPerWeek = 0, Forecast = DryWeek(At(Monday, 8)) }).Week.Days.Should().AllSatisfy(day => day.Kind.Should().Be(W));
    }

    [Test]
    public void a_walk_logged_today_freezes_the_plan_and_ticks_today_off()
    {
        var first = Make(Morning(Monday));

        var again = Make(Morning(Monday, Played(Monday, 18, SessionVariant.Walk)), first);

        again.Should().BeEquivalentTo(new { Version = 2, Kind = PlanKind.Outdoor, Done = true });
        again.Walk.Should().Be(first.Walk);
        again.Week.Days[0].Should().BeEquivalentTo(new { Kind = W, Done = true });
    }

    [TestCase(80, 23)]
    [TestCase(50, 18)]
    [TestCase(30, 12)]
    public void the_first_walks_start_from_20_minutes_times_the_readiness_factor(int readiness, int minutes)
    {
        var plan = Make(Morning(Monday) with { Metrics = Ready(Monday, readiness) });

        plan.TargetMinutes.Should().Be(minutes);
        plan.Walk.Minutes.Should().Be(minutes);
    }

    [Test]
    public void the_walk_is_the_median_of_the_last_6_walks_times_the_readiness_factor()
    {
        var plan = Make(Morning(Monday, Walks(Sunday, 6, 30).ToArray()) with { Metrics = Ready(Monday, 50) });

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Outdoor, TargetMinutes = 27 });
        plan.Session.Minutes.Should().Be(10, "walks don't move the indoor baseline");
    }

    [Test]
    public void walks_have_their_own_week_cap()
    {
        var sessions = Walks(Wednesday, 3, 25).Append(Played(Monday.AddDays(-7), 60, SessionVariant.Walk)).ToArray();

        var plan = Make(Morning(Thursday, sessions) with { Forecast = DryWeek(At(Thursday, 8)), StrengthPerWeek = 0 });

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Rest, Headline = "Rustdag", TargetMinutes = 0 });
        plan.Reasons[0].Text.Should().Be("Weekgrens bereikt: 75 van 76 minuten");
        plan.Walk.Should().Be(PlannedWalk.None);
        plan.Lighter.Minutes.Should().BeInRange(9, 10, "the rest day keeps its 10 indoor minutes");
    }

    [Test]
    public void indoor_minutes_don_t_use_up_the_walks_week_cap()
    {
        var sessions = Daily(Wednesday, 3, 25).Append(Played(Monday.AddDays(-7), 60)).ToArray();

        var plan = Make(Morning(Thursday, sessions) with { Forecast = DryWeek(At(Thursday, 8)) });

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Outdoor, TargetMinutes = 18 });
        plan.Session.Should().Be(PlannedSession.None, "the indoor cap is used up: 75 of 76 minutes");
    }

    [Test]
    public void a_break_shrinks_the_walk_as_well()
    {
        var plan = Make(Morning(Monday, Played(Monday.AddDays(-10), 10)) with { Metrics = Ready(Monday, 50) });

        plan.TargetMinutes.Should().Be(12, "20 minus 35% is 13, times 0.9");
        plan.Reasons.Select(reason => reason.Text).Should().Contain("10 dagen geen training: iets korter");
    }

    [Test]
    public void a_rest_day_offers_no_walk_and_lays_out_the_week_from_tomorrow()
    {
        var plan = Make(Morning(Monday) with { Metrics = Ready(Monday, 21) });

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Rest, Weather = "Droog de hele dag · 6°C" });
        plan.Walk.Should().Be(PlannedWalk.None);
        plan.LighterWalk.Should().Be(PlannedWalk.None);
        plan.Week.Days.Select(day => day.Kind).Should().Equal(WeekDayKind.Rest, W, S, S, W, W, S);
    }

    [Test]
    public void after_an_unwell_stop_there_is_no_walk_and_today_rests()
    {
        var unwell = Played(Sunday, 10, outcome: SessionOutcome.Stopped) with { Stop = new SessionStop { Reason = StopReason.Unwell } };

        var plan = Make(Morning(Monday, unwell));

        plan.Should().BeEquivalentTo(new { Kind = PlanKind.Rest, Unwell = true });
        plan.Walk.Should().Be(PlannedWalk.None);
        plan.Week.Days[0].Kind.Should().Be(WeekDayKind.Rest);
    }
}
