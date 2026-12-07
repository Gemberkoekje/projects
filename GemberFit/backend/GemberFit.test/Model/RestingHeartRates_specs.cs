using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class RestingHeartRates_specs
{
    [Test]
    public void a_night_rests_at_its_lowest_30_minute_average()
    {
        var day = Saturday;
        var history = new[]
        {
            Flat("early", At(day, 0), At(day, 2), 60),
            Flat("low", At(day, 2), At(day, 3), 52),
            Flat("late", At(day, 3), At(day, 7), 58),
        };

        Resting(history, [Night("n", At(day, 0), At(day, 7))]).Night(day).Should().Be(52);
    }

    [Test]
    public void a_dip_shorter_than_30_minutes_is_averaged_with_its_surroundings()
    {
        var day = Saturday;
        var history = new[]
        {
            Flat("early", At(day, 0), At(day, 3), 60),
            Flat("dip", At(day, 3), At(day, 3, 10), 45),
            Flat("late", At(day, 3, 10), At(day, 7), 60),
        };

        Resting(history, [Night("n", At(day, 0), At(day, 7))]).Night(day).Should().Be(55);
    }

    [Test]
    public void a_night_without_30_covered_minutes_in_a_row_has_no_resting_heart_rate()
    {
        var day = Saturday;

        Resting([Flat("sparse", At(day, 0), At(day, 7), 50, every: 20)], [Night("n", At(day, 0), At(day, 7))]).Night(day).Should().Be(0);
    }

    [Test]
    public void the_baseline_is_the_median_of_the_14_nights_before()
    {
        var nights = new[] { 62, 64, 56, 57, 57 }
            .Select((bpm, index) => (Day: Saturday.AddDays(index - 5), Bpm: bpm))
            .ToArray();
        var resting = Resting(
            nights.Select(night => Flat($"hr-{night.Day}", At(night.Day, 1), At(night.Day, 5), night.Bpm)),
            nights.Select(night => Night($"n-{night.Day}", At(night.Day, 0), At(night.Day, 6))));

        resting.Baseline(Saturday).Should().Be(57);
        resting.Baseline(Saturday.AddDays(-3)).Should().Be(63);
    }

    [Test]
    public void before_the_first_night_the_first_night_stands_in()
    {
        var resting = Resting([Flat("hr", At(Saturday, 1), At(Saturday, 5), 58)], [Night("n", At(Saturday, 0), At(Saturday, 6))]);

        resting.Baseline(Saturday.AddDays(-30)).Should().Be(58);
        resting.Baseline(Saturday).Should().Be(58);
    }

    [Test]
    public void without_any_night_the_default_stands_in()
    {
        Resting([], []).Baseline(Saturday).Should().Be(Settings.DefaultRestingHeartRate);
    }

    private static RestingHeartRates Resting(IEnumerable<HeartRate> heartRates, IEnumerable<SleepSession> sessions)
        => RestingHeartRates.Build(SleepDays.Build(sessions, Zone), HeartRateSeries.Build(heartRates, Settings), Settings);
}
