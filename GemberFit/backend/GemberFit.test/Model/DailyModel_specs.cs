using System.Globalization;
using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class DailyModel_specs
{
    private static readonly DateOnly Friday = Saturday.AddDays(-1);

    [Test]
    public void the_sample_day_with_a_lock_shows_step_lock_minutes()
    {
        // Twenty minutes at 110 steps a minute, the band reading the steps instead of the pulse.
        var walk = Enumerable.Range(0, 20).Select(minute => minute % 2 == 0 ? 108 : 112).ToArray();
        var day = Run(WalkDay(Saturday, At(Saturday, 10), walk, stepsPerMinute: 110), DayAfter(Saturday)).Single(row => row.Date == Saturday);

        day.StepLockMinutes.Should().Be(20);
        day.Load.Should().BeApproximately(walk.Sum(bpm => Trimp55(bpm)) * Settings.StepLockWeight, 0.01);
        day.LoadSource.Should().Be(LoadSource.HeartRate);
    }

    [Test]
    public void the_real_saturday_counts_both_walks_in_full()
    {
        // As on 5 December: about 110 steps a minute, heart rate rising from 70 to 124 and from 83
        // to 131, with at most 2 minutes in a row within 5 bpm of the cadence.
        int[] first = [70, 76, 82, 88, 94, 100, 104, 113, 117, 120, 122, 124];
        int[] second = [83, 92, 101, 107, 112, 118, 124, 128, 131];
        int[] cooling = [115, 100, 85, 72];
        var history = new HealthHistory
        {
            HeartRates =
            [
                Flat("night", At(Saturday, 0), At(Saturday, 7), 55, every: 10),
                Flat("morning", At(Saturday, 7), At(Saturday, 11, 40), 65),
                Beats("walk-1", At(Saturday, 11, 40), [.. first, .. cooling]),
                Flat("between", At(Saturday, 11, 56), At(Saturday, 12, 07), 65),
                Beats("walk-2", At(Saturday, 12, 07), [.. second, .. cooling]),
                Flat("afternoon", At(Saturday, 12, 20), At(Saturday, 23), 65),
            ],
            SleepSessions = [Night("sleep", At(Saturday, 0), At(Saturday, 7))],
            StepHours = [.. Steps(At(Saturday, 11, 40), At(Saturday, 11, 52), 110), .. Steps(At(Saturday, 12, 07), At(Saturday, 12, 16), 110)],
        };

        var day = Run(history, DayAfter(Saturday)).Single(row => row.Date == Saturday);

        day.StepLockMinutes.Should().Be(0);
        day.Load.Should().BeApproximately(first.Concat(second).Concat(cooling).Concat(cooling).Sum(bpm => Trimp55(bpm)), 0.01);
        day.Steps.Should().Be(21 * 110);
        day.RestingHeartRate.Should().Be(55);
        day.MaxHeartRate.Should().Be(185);
    }

    [Test]
    public void a_day_with_full_coverage_is_heart_rate_only()
    {
        var day = Run(QuietDay(Saturday), DayAfter(Saturday)).Single(row => row.Date == Saturday);

        day.LoadSource.Should().Be(LoadSource.HeartRate);
        day.CoverageHours.Should().Be(16);
        day.SleepMinutes.Should().Be(7 * 60);
        day.Load.Should().Be(0);
    }

    [Test]
    public void a_day_with_low_coverage_adds_the_steps_of_its_uncovered_waking_minutes()
    {
        var history = SteadyWalkDay(Friday).Plus(new HealthHistory
        {
            HeartRates =
            [
                Flat("night-2", At(Saturday, 0), At(Saturday, 7), 55, every: 10),
                Flat("morning-2", At(Saturday, 7), At(Saturday, 12), 65),
            ],
            SleepSessions = [Night("sleep-2", At(Saturday, 0), At(Saturday, 7))],
            StepHours = Steps(At(Saturday, 14), At(Saturday, 15), 50),
        });

        var day = Run(history, DayAfter(Saturday)).Single(row => row.Date == Saturday);

        day.LoadSource.Should().Be(LoadSource.HeartRateAndSteps);
        day.CoverageHours.Should().Be(5);
        day.Load.Should().BeApproximately(3000 * SteadyWalkFactor(), 0.01);
    }

    [Test]
    public void a_day_without_heart_rate_is_its_steps_times_the_factor()
    {
        var history = SteadyWalkDay(Friday).Plus(new HealthHistory { StepHours = Steps(At(Saturday, 14), At(Saturday, 16), 40) });

        var day = Run(history, DayAfter(Saturday)).Single(row => row.Date == Saturday);

        day.LoadSource.Should().Be(LoadSource.Steps);
        day.Load.Should().BeApproximately(4800 * SteadyWalkFactor(), 0.01);
    }

    [Test]
    public void before_any_heart_rate_the_default_factor_stands_in()
    {
        var day = Run(new HealthHistory { StepHours = Steps(At(Saturday, 14), At(Saturday, 15), 50) }, DayAfter(Saturday))[0];

        day.LoadSource.Should().Be(LoadSource.Steps);
        day.Load.Should().Be(Math.Round(3000 * Settings.DefaultStepsFactor, 2));
    }

    [Test]
    public void a_day_without_any_data_takes_the_median_load_of_the_days_before()
    {
        var rows = Run(StepDays(1000, 3000, 2000, 0, 4000), DayAfter(Saturday));

        rows[3].LoadSource.Should().Be(LoadSource.Estimate);
        rows[3].Load.Should().Be(6);
    }

    [Test]
    public void buffer_and_fatigue_start_at_the_mean_load_of_the_first_7_days()
    {
        var rows = Run(StepDays(1000, 3000, 2000, 1000, 3000, 2000, 2000, 2000), DayAfter(Saturday));

        rows[0].Buffer.Should().Be(Math.Round(6 + ((3 - 6) * (1 - Math.Exp(-1 / 42.0))), 2));
        rows[0].Fatigue.Should().Be(Math.Round(6 + ((3 - 6) * (1 - Math.Exp(-1 / 7.0))), 2));
    }

    [Test]
    public void a_steady_load_keeps_readiness_at_60()
    {
        var rows = Run(StepDays(Enumerable.Repeat(2000, 10).ToArray()), DayAfter(Saturday));

        rows.Should().AllSatisfy(row =>
        {
            row.Buffer.Should().Be(6);
            row.Form.Should().Be(0);
            row.Readiness.Should().Be(60);
        });
    }

    [Test]
    public void a_heavy_day_lowers_readiness()
    {
        var rows = Run(StepDays(2000, 2000, 2000, 2000, 2000, 2000, 2000, 8000), DayAfter(Saturday));

        rows.Single(row => row.Date == Friday).Readiness.Should().Be(60);
        rows.Single(row => row.Date == Saturday).Readiness.Should().BeLessThan(60);
    }

    [Test]
    public void today_is_worked_out_and_marked_incomplete()
    {
        var rows = Run(StepDays(2000, 2000), At(Saturday, 15));

        rows.Select(row => (row.Date, row.Complete)).Should().Equal((Friday, true), (Saturday, false));
    }

    [Test]
    public void days_after_the_data_up_to_today_are_estimated()
    {
        var rows = Run(StepDays(2000), At(Saturday.AddDays(3), 15));

        rows.Should().HaveCount(4);
        rows.Skip(1).Should().AllSatisfy(row => row.LoadSource.Should().Be(LoadSource.Estimate));
    }

    [TestCase("2026-10-25", 25)]
    [TestCase("2027-03-28", 23)]
    public void a_day_follows_the_local_clock_across_a_daylight_saving_change(string date, int hours)
    {
        var day = DateOnly.Parse(date, CultureInfo.InvariantCulture);

        var rows = Run(new HealthHistory { StepHours = Steps(At(day, 0), At(day.AddDays(1), 0), 1) }, DayAfter(day));

        rows[0].Date.Should().Be(day);
        rows[0].Steps.Should().Be(hours * 60);
        rows[1].Steps.Should().Be(0);
    }

    [Test]
    public void recomputing_gives_identical_rows_whatever_order_the_data_comes_in()
    {
        var history = SteadyWalkDay(Friday.AddDays(-1)).Plus(QuietDay(Friday)).Plus(StepDays(0, 4000));

        var first = Run(history, DayAfter(Saturday));
        var second = Run(history.Reversed(), DayAfter(Saturday));

        second.Should().Equal(first);
        MetricsFingerprint.Of(second).Should().Be(MetricsFingerprint.Of(first));
    }

    [Test]
    public void the_fingerprint_changes_with_the_data()
    {
        var before = Run(StepDays(2000, 2000), DayAfter(Saturday));
        var after = Run(StepDays(2000, 2100), DayAfter(Saturday));

        MetricsFingerprint.Of(after).Should().NotBe(MetricsFingerprint.Of(before));
    }

    [Test]
    public void no_data_gives_no_rows()
    {
        Run(HealthHistory.Empty, DayAfter(Saturday)).Should().BeEmpty();
    }

    /// <summary>A full day with a 30-minute walk at 120 bpm and 100 steps a minute: no step-lock.</summary>
    private static HealthHistory SteadyWalkDay(DateOnly day)
        => WalkDay(day, At(day, 10), Enumerable.Repeat(120, 30).ToArray(), stepsPerMinute: 100);

    /// <summary>The TRIMP per step of <see cref="SteadyWalkDay"/>, its only hours with load or steps.</summary>
    private static double SteadyWalkFactor() => Trimp55(120) / 100;

    /// <summary>Days of steps only, ending on <see cref="Saturday"/>: each day's steps, spread over the afternoon.</summary>
    private static HealthHistory StepDays(params int[] perDay)
    {
        var first = Saturday.AddDays(1 - perDay.Length);
        return new HealthHistory
        {
            StepHours = perDay
                .Select((steps, index) => (Day: first.AddDays(index), Steps: steps))
                .Where(day => day.Steps > 0)
                .SelectMany(day => Steps(At(day.Day, 14), At(day.Day, 14).AddMinutes(100), day.Steps / 100))
                .ToArray(),
        };
    }
}
