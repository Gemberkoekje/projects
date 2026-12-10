using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;

namespace GemberFit.test.Planning;

public sealed class Planner_specs
{
    private static readonly DateOnly Sunday = Monday.AddDays(-1);

    private static readonly DateOnly Thursday = Monday.AddDays(3);

    [Test]
    public void a_first_start_is_a_10_minute_session_at_the_bottom_of_every_ladder()
    {
        var plan = Make(new PlanningHistory { Today = Monday });

        plan.Should().BeEquivalentTo(new
        {
            Id = "2026-12-07",
            Date = Monday,
            Version = 1,
            Kind = PlanKind.Indoor,
            Readiness = 60,
            Headline = "Gewone training",
            TargetMinutes = 10,
            Unwell = false,
            Done = false,
            PlannerVersion = Planner.Version,
        });
        plan.Session.Minutes.Should().Be(10);
        plan.Session.Items.Select(item => (item.Exercise.Id, item.Exercise.Target)).Should().Equal(
            ("push-wall", 8),
            ("legs-sit-stand-hands", 8),
            ("pull-prone-y", 8),
            ("hinge-bridge", 8),
            ("core-wall-plank", 20));
        plan.Reasons.Should().ContainSingle().Which.Should().Be(new PlanReason { Tone = ReasonTone.Note, Text = "Nog geen gegevens van het bandje" });
    }

    [Test]
    public void with_a_band_in_a_door_anchor_the_pull_is_the_light_band_row()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Gear = Gear.Nothing with { Band = true, DoorAnchor = true } });

        plan.Session.Items[2].Exercise.Should().BeEquivalentTo(new { Id = "pull-band-row-light", Target = 10, Where = "Elastiek · deuranker" });
        plan.Session.Items[2].Easier.Should().BeEquivalentTo(new { Id = "pull-prone-y", Target = 8 }, "the no-band rung is one down (D46)");
    }

    [Test]
    public void with_only_a_fitness_ring_the_pull_is_pulling_it_apart()
    {
        var pull = Make(new PlanningHistory { Today = Monday, Gear = Gear.Nothing with { Ring = true } }).Session.Items[2];

        pull.Exercise.Should().BeEquivalentTo(new { Id = "pull-ring-apart", Target = 8, Where = "Staand · fitnessring" });
        pull.Easier.Should().BeEquivalentTo(new { Id = "pull-prone-y", Target = 8 });
    }

    [Test]
    public void without_a_band_the_pull_is_done_lying_on_the_bed()
    {
        var pull = Make(new PlanningHistory { Today = Monday }).Session.Items[2];

        pull.Exercise.Should().BeEquivalentTo(new { Id = "pull-prone-y", Where = "Op bed" });
        pull.Easier.Should().BeEquivalentTo(new { Id = "pull-prone-y", Target = 5 }, "at the bottom, 60% of the target");
    }

    [Test]
    public void with_a_mat_the_lying_moves_are_done_on_it()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Gear = Gear.Nothing with { Mat = true } });

        plan.Session.Items.Select(item => (item.Exercise.Id, item.Exercise.Where)).Should().Contain([
            ("pull-prone-y", "Op de mat"),
            ("hinge-bridge", "Op de mat"),
        ]);
        plan.Session.Items[0].Exercise.Where.Should().Be("Staand");
    }

    [Test]
    public void switching_on_equipment_makes_a_new_version_of_today_s_plan()
    {
        var first = Make(new PlanningHistory { Today = Monday });

        var again = Make(new PlanningHistory { Today = Monday, Gear = Gear.All }, first);

        again.Version.Should().Be(2);
        again.Session.Items[2].Exercise.Id.Should().Be("pull-band-row-light");
    }

    [Test]
    public void on_the_third_day_in_a_row_the_band_row_steps_down_to_the_ring()
    {
        var history = new PlanningHistory
        {
            Today = Monday,
            Gear = Gear.All,
            Sessions = [
                Played(Monday.AddDays(-2), 10, exercises: Did("pull-band-row-light", 10, 10)),
                Played(Monday.AddDays(-1), 10, exercises: Did("pull-band-row-light", 10, 10)),
            ],
        };

        Make(history).Session.Items[2].Exercise.Id.Should().Be("pull-ring-apart");
    }

    [Test]
    public void the_first_session_is_10_minutes_on_a_good_day_too()
    {
        Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80) }).TargetMinutes.Should().Be(10);
    }

    [TestCase(80, 23, "Je mag iets meer doen")]
    [TestCase(50, 18, "Gewone training")]
    [TestCase(30, 12, "Rustig aan vandaag")]
    public void readiness_scales_the_median_of_the_last_6_sessions(int readiness, int minutes, string headline)
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, readiness), Sessions = Daily(Sunday, 6).ToArray() });

        plan.Kind.Should().Be(PlanKind.Indoor);
        plan.Readiness.Should().Be(readiness);
        plan.TargetMinutes.Should().Be(minutes);
        plan.Headline.Should().Be(headline);
    }

    [Test]
    public void under_25_it_is_a_rest_day_with_the_10_minute_option()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 21), Sessions = Daily(Sunday, 6).ToArray() });

        plan.Kind.Should().Be(PlanKind.Rest);
        plan.Headline.Should().Be("Rustdag");
        plan.TargetMinutes.Should().Be(0);
        plan.Session.Should().Be(PlannedSession.None);
        plan.Lighter.Variant.Should().Be(SessionVariant.Lighter);
        plan.Lighter.Minutes.Should().BeInRange(9, 10);
    }

    [TestCase(3, 18)]
    [TestCase(7, 14)]
    [TestCase(14, 10)]
    public void after_a_break_the_baseline_shrinks_5_percent_a_day_from_the_4th_day(int daysOff, int minutes)
    {
        // 20 minutes × 0.9; after 7 days 4 × 5% off, after 14 days 55% off but never under 10 minutes.
        var plan = Make(new PlanningHistory
        {
            Today = Monday,
            Metrics = Ready(Monday, 50),
            Sessions = Daily(Monday.AddDays(-daysOff), 6).ToArray(),
        });

        plan.TargetMinutes.Should().Be(minutes);
    }

    [Test]
    public void a_break_is_named()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 50), Sessions = Daily(Monday.AddDays(-7), 6).ToArray() });

        plan.Reasons[0].Should().Be(new PlanReason { Tone = ReasonTone.Lowers, Text = "7 dagen geen training: iets korter" });
    }

    [Test]
    public void the_week_stays_within_110_percent_of_the_last_week_with_sessions_plus_10()
    {
        // Last week 60 minutes, so 76 this week; 60 done leaves 16 of the 23 readiness asks for.
        var plan = Make(new PlanningHistory
        {
            Today = Thursday,
            Metrics = Ready(Thursday, 80),
            Sessions = [.. Daily(Monday.AddDays(-4), 3), .. Daily(Thursday.AddDays(-1), 3)],
        });

        plan.Kind.Should().Be(PlanKind.Indoor);
        plan.TargetMinutes.Should().Be(16);
        plan.Reasons[0].Should().Be(new PlanReason { Tone = ReasonTone.Lowers, Text = "Weekgrens: nog 16 minuten deze week" });
    }

    [Test]
    public void a_used_up_week_is_a_rest_day_with_the_10_minute_option()
    {
        var plan = Make(new PlanningHistory
        {
            Today = Thursday,
            Metrics = Ready(Thursday, 80),
            Sessions = [.. Daily(Monday.AddDays(-4), 3), .. Daily(Thursday.AddDays(-1), 3), Played(Thursday.AddDays(-1), 10)],
        });

        plan.Kind.Should().Be(PlanKind.Rest);
        plan.Headline.Should().Be("Rustdag");
        plan.Lighter.Minutes.Should().BeInRange(9, 10);
        plan.Reasons[0].Should().Be(new PlanReason { Tone = ReasonTone.Lowers, Text = "Weekgrens bereikt: 70 van 76 minuten" });
    }

    [Test]
    public void the_first_week_has_no_cap()
    {
        var plan = Make(new PlanningHistory { Today = Thursday, Metrics = Ready(Thursday, 80), Sessions = Daily(Thursday.AddDays(-1), 3).ToArray() });

        plan.TargetMinutes.Should().Be(23);
    }

    [Test]
    public void only_completed_proposals_make_the_baseline()
    {
        var plan = Make(new PlanningHistory
        {
            Today = Monday,
            Metrics = Ready(Monday, 50),
            Sessions =
            [
                .. Daily(Sunday.AddDays(-1), 6),
                Played(Sunday, 10, SessionVariant.Lighter),
                Played(Sunday, 40, outcome: SessionOutcome.Stopped),
            ],
        });

        plan.TargetMinutes.Should().Be(18);
    }

    [Test]
    public void an_exercise_done_two_days_running_is_replaced_by_its_easier_version_on_the_third()
    {
        var library = StartingAt("push-counter");
        var history = new PlanningHistory
        {
            Today = Monday,
            Sessions =
            [
                Played(Sunday.AddDays(-1), 10, exercises: Did("push-counter", 8, 8)),
                Played(Sunday, 10, exercises: Did("push-counter", 8, 8)),
            ],
        };

        var plan = Planner.Make(history, Plan.None, library, Numbers, Settings);

        plan.Session.Items[0].Exercise.Id.Should().Be("push-wall");
    }

    [Test]
    public void one_day_off_in_between_keeps_the_exercise()
    {
        var library = StartingAt("push-counter");
        var history = new PlanningHistory
        {
            Today = Monday,
            Sessions =
            [
                Played(Sunday.AddDays(-2), 10, exercises: Did("push-counter", 8, 8)),
                Played(Sunday, 10, exercises: Did("push-counter", 8, 8)),
            ],
        };

        Planner.Make(history, Plan.None, library, Numbers, Settings).Session.Items[0].Exercise.Id.Should().Be("push-counter");
    }

    [Test]
    public void at_the_bottom_of_a_ladder_the_exercise_stays_three_days_running()
    {
        var plan = Make(new PlanningHistory
        {
            Today = Monday,
            Sessions =
            [
                Played(Sunday.AddDays(-1), 10, exercises: Did("push-wall", 8, 8)),
                Played(Sunday, 10, exercises: Did("push-wall", 8, 8)),
            ],
        });

        plan.Session.Items[0].Exercise.Id.Should().Be("push-wall");
    }

    [Test]
    public void a_plank_held_4_seconds_of_20_asks_for_4_seconds_next_time()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Sessions = [Played(Sunday, 10, exercises: Did("core-wall-plank", 20, 4))] });

        var plank = plan.Session.Items.Single(item => item.Exercise.Id == "core-wall-plank");
        plank.Exercise.Target.Should().Be(4);
        plank.Easier.Should().BeEquivalentTo(new { Id = "core-wall-plank", Target = 2 });
    }

    [Test]
    public void what_you_managed_stays_the_target()
    {
        var plan = Make(new PlanningHistory
        {
            Today = Monday,
            Sessions =
            [
                Played(Sunday.AddDays(-1), 10, exercises: Did("core-wall-plank", 20, 4)),
                Played(Sunday, 10, exercises: Did("core-wall-plank", 4, 4)),
            ],
        });

        plan.Session.Items.Single(item => item.Exercise.Id == "core-wall-plank").Exercise.Target.Should().Be(4);
    }

    [TestCase(8, new[] { 8 }, 8)]
    [TestCase(8, new[] { 12 }, 8)]
    [TestCase(10, new[] { 6, 9 }, 9)]
    [TestCase(8, new[] { 3 }, 3)]
    [TestCase(8, new[] { 0 }, 1)]
    public void the_best_set_under_the_target_is_the_next_target(int target, int[] done, int next)
    {
        var plan = Make(new PlanningHistory { Today = Monday, Sessions = [Played(Sunday, 10, exercises: Did("push-wall", target, done))] });

        plan.Session.Items[0].Exercise.Target.Should().Be(next);
    }

    [Test]
    public void a_lighter_session_does_not_lower_a_target()
    {
        var plan = Make(new PlanningHistory
        {
            Today = Monday,
            Sessions = [Played(Sunday, 10, SessionVariant.Lighter, exercises: Did("core-wall-plank", 12, 3))],
        });

        plan.Session.Items.Single(item => item.Exercise.Id == "core-wall-plank").Exercise.Target.Should().Be(20);
    }

    [Test]
    public void a_makkelijker_set_does_not_lower_a_target()
    {
        var easier = new ExerciseLog
        {
            ExerciseId = "core-wall-plank",
            Target = 20,
            Sets = [new SetLog { ExerciseId = "core-wall-plank", Target = 12, Done = 5 }],
        };

        var plan = Make(new PlanningHistory { Today = Monday, Sessions = [Played(Sunday, 10, exercises: easier)] });

        plan.Session.Items.Single(item => item.Exercise.Id == "core-wall-plank").Exercise.Target.Should().Be(20);
    }

    [Test]
    public void an_unwell_stop_means_rest_without_the_option_and_readiness_at_most_25()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80), Sessions = [Unwell(Sunday)] });

        plan.Should().BeEquivalentTo(new
        {
            Kind = PlanKind.Rest,
            Unwell = true,
            Readiness = 25,
            Headline = "Rust tot het weer gaat",
            TargetMinutes = 0,
        });
        plan.Session.Should().Be(PlannedSession.None);
        plan.Lighter.Should().Be(PlannedSession.None);
        plan.Reasons[0].Should().Be(new PlanReason { Tone = ReasonTone.Lowers, Text = "Gisteren gestopt: duizelig of onwel" });
    }

    [Test]
    public void ik_voel_me_weer_goed_ends_it()
    {
        var plan = Make(new PlanningHistory
        {
            Today = Monday,
            Metrics = Ready(Monday, 80),
            Sessions = [Unwell(Sunday)],
            FeelFines = [new FeelFine { Id = "fine-1", At = At(Monday, 8) }],
        });

        plan.Kind.Should().Be(PlanKind.Indoor);
        plan.Unwell.Should().BeFalse();
        plan.Readiness.Should().Be(80);
    }

    [Test]
    public void feeling_fine_before_the_stop_does_not_end_it()
    {
        var plan = Make(new PlanningHistory
        {
            Today = Monday,
            Sessions = [Unwell(Sunday)],
            FeelFines = [new FeelFine { Id = "fine-1", At = At(Sunday, 8) }],
        });

        plan.Unwell.Should().BeTrue();
    }

    [Test]
    public void the_unwell_rest_names_the_day_of_the_stop()
    {
        Make(new PlanningHistory { Today = Monday, Sessions = [Unwell(Monday)] }).Reasons[0].Text.Should().Be("Vandaag gestopt: duizelig of onwel");
        Make(new PlanningHistory { Today = Monday, Sessions = [Unwell(Monday.AddDays(-4))] }).Reasons[0].Text.Should().Be("Op 3 december gestopt: duizelig of onwel");
    }

    [Test]
    public void an_unwell_stop_changes_even_a_plan_that_is_done()
    {
        var stored = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80) });

        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80), Sessions = [Unwell(Monday)] }, stored);

        plan.Should().BeEquivalentTo(new { Version = 2, Kind = PlanKind.Rest, Unwell = true, Done = true });
    }

    [Test]
    public void other_stop_reasons_change_nothing_yet()
    {
        var stopped = Played(Sunday, 6, outcome: SessionOutcome.Stopped) with { Stop = new SessionStop { Reason = StopReason.Muscle, AtSecond = 300 } };

        Make(new PlanningHistory { Today = Monday, Sessions = [stopped] }).Kind.Should().Be(PlanKind.Indoor);
    }

    [Test]
    public void after_the_first_session_of_the_day_the_plan_stays_and_is_done()
    {
        var before = new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80), Sessions = Daily(Sunday, 6).ToArray() };
        var stored = Make(before);

        var after = before with { Metrics = Ready(Monday, 30), Sessions = [.. before.Sessions, Played(Monday, stored.Session.Minutes)] };
        var plan = Make(after, stored);

        plan.Should().BeEquivalentTo(stored with { Version = 2, Done = true }, options => options.Excluding(plan => plan.Week));
        plan.Week.Days[0].Should().BeEquivalentTo(new { Kind = WeekDayKind.Strength, Done = true }, "only the week follows, to tick today off");
        plan.Week.StrengthDone.Should().Be(1);
    }

    [Test]
    public void the_same_data_gives_the_same_plan_and_version()
    {
        var history = new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80), Sessions = Daily(Sunday, 6).ToArray() };
        var first = Make(history);

        var second = Make(history, first);

        second.Should().BeSameAs(first);
    }

    [Test]
    public void a_change_gives_the_next_version()
    {
        var stored = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80), Sessions = Daily(Sunday, 6).ToArray() });

        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 50), Sessions = Daily(Sunday, 6).ToArray() }, stored);

        plan.Version.Should().Be(2);
        plan.TargetMinutes.Should().Be(18);
    }

    [Test]
    public void yesterday_s_plan_does_not_count_as_today_s()
    {
        var yesterday = Make(new PlanningHistory { Today = Sunday });

        Make(new PlanningHistory { Today = Monday }, yesterday).Should().BeEquivalentTo(new { Date = Monday, Version = 1 });
    }

    [Test]
    public void readiness_uses_yesterday_s_buffer_and_fatigue_with_last_night()
    {
        DailyMetrics[] metrics =
        [
            new DailyMetrics { Date = Sunday, Buffer = 20, Fatigue = 20 },
            new DailyMetrics { Date = Monday, Buffer = 20, Fatigue = 40, RestingHeartRate = 57, RestingBaseline = 57, SleepMinutes = 300 },
        ];

        // 60 from yesterday's form, minus 10 for the short night.
        Make(new PlanningHistory { Today = Monday, Metrics = metrics }).Readiness.Should().Be(50);
    }

    [Test]
    public void the_reasons_of_an_ordinary_day()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Days(yesterdayLoad: 15, resting: 57, baseline: 57, sleep: 353, coverage: 15.4) });

        plan.Reasons.Should().Equal(
            new PlanReason { Tone = ReasonTone.Lowers, Text = "Gisteren zwaarder belast dan normaal" },
            new PlanReason { Tone = ReasonTone.Normal, Text = "Rusthartslag 57, normaal voor jou" },
            new PlanReason { Tone = ReasonTone.Lowers, Text = "Korte nacht: 5 uur 53" },
            new PlanReason { Tone = ReasonTone.Note, Text = "Bandje gisteren 15 uur gedragen" });
    }

    [TestCase(25, "Gisteren veel zwaarder belast dan normaal")]
    [TestCase(10, "Gisteren normaal belast")]
    [TestCase(4.9, "Gisteren lichter belast dan normaal")]
    public void yesterday_s_load_against_the_14_days_before(double load, string text)
    {
        Make(new PlanningHistory { Today = Monday, Metrics = Days(yesterdayLoad: load) }).Reasons[0].Text.Should().Be(text);
    }

    [Test]
    public void a_raised_resting_heart_rate_lowers()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Days(resting: 66, baseline: 58) });

        plan.Reasons.Should().Contain(new PlanReason { Tone = ReasonTone.Lowers, Text = "Rusthartslag 66, 8 hoger dan normaal" });
    }

    [Test]
    public void a_long_night_and_a_short_wear_are_said_as_they_are()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Days(sleep: 485, coverage: 6.2) });

        plan.Reasons.Should().Contain(new PlanReason { Tone = ReasonTone.Normal, Text = "8 uur 05 geslapen" })
            .And.Contain(new PlanReason { Tone = ReasonTone.Note, Text = "Bandje gisteren maar 6 uur gedragen" });
    }

    [Test]
    public void without_last_night_the_reasons_say_so()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = [new DailyMetrics { Date = Sunday, Buffer = 20, Fatigue = 20, CoverageHours = 15 }] });

        plan.Reasons.Should().Contain(new PlanReason { Tone = ReasonTone.Note, Text = "Nog geen rusthartslag van vannacht" })
            .And.Contain(new PlanReason { Tone = ReasonTone.Note, Text = "Nog geen slaap van vannacht" });
    }

    [Test]
    public void there_are_at_most_four_reasons()
    {
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Days(yesterdayLoad: 15), Sessions = [Unwell(Sunday)] });

        plan.Reasons.Should().HaveCount(4);
        plan.Reasons[0].Text.Should().Be("Gisteren gestopt: duizelig of onwel");
    }

    [Test]
    public void the_lighter_session_plays_the_easier_versions_and_at_the_bottom_60_percent()
    {
        var lighter = Make(new PlanningHistory { Today = Monday }).Lighter;

        lighter.Variant.Should().Be(SessionVariant.Lighter);
        lighter.Items.Select(item => (item.Exercise.Id, item.Exercise.Target)).Should().Equal(
            ("push-wall", 5),
            ("legs-sit-stand-hands", 5),
            ("pull-prone-y", 5),
            ("hinge-bridge", 5),
            ("core-wall-plank", 12));
    }

    [Test]
    public void above_the_bottom_the_lighter_session_plays_the_rung_below_at_its_own_target()
    {
        var plan = Planner.Make(new PlanningHistory { Today = Monday }, Plan.None, StartingAt("push-table"), Numbers, Settings);

        plan.Session.Items[0].Easier.Should().BeEquivalentTo(new { Id = "push-counter", Target = 8 });
        plan.Lighter.Items[0].Exercise.Should().BeEquivalentTo(new { Id = "push-counter", Target = 8 });
    }

    /// <summary>A session stopped as unwell, 6 minutes in.</summary>
    private static SessionLog Unwell(DateOnly day) => Played(day, 6, outcome: SessionOutcome.Stopped) with
    {
        Stop = new SessionStop { Reason = StopReason.Unwell, AtSecond = 360, ExerciseId = "push-wall" },
    };

    /// <summary>Fifteen days of rows: a load of 10 a day, then yesterday and last night as given.</summary>
    private static DailyMetrics[] Days(double yesterdayLoad = 10, double resting = 57, double baseline = 57, int sleep = 450, double coverage = 15)
    {
        var before = Enumerable.Range(2, 14).Select(back => new DailyMetrics { Date = Monday.AddDays(-back), Load = 10, Buffer = 10, Fatigue = 10 });
        return
        [
            .. before.OrderBy(row => row.Date),
            new DailyMetrics { Date = Sunday, Load = yesterdayLoad, Buffer = 10, Fatigue = 10, CoverageHours = coverage },
            new DailyMetrics { Date = Monday, RestingHeartRate = resting, RestingBaseline = baseline, SleepMinutes = sleep },
        ];
    }
}
