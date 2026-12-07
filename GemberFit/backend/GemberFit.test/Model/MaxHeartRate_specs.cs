using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class MaxHeartRate_specs
{
    private static readonly DateTimeOffset Start = At(Saturday, 10);

    [Test]
    public void an_entered_maximum_wins_over_the_age()
    {
        MaxHeartRate.For(new Profile { Age = 40, MaxHeartRateOverride = 190 }, measured: 0, Settings)
            .Should().Be(new MaxHeartRate { Value = 190, Source = MaxHeartRateSource.Entered });
    }

    [TestCase(40, 180)]
    [TestCase(35, 184)]
    [TestCase(25, 191)]
    public void without_an_entry_it_is_estimated_from_the_age(int age, int expected)
    {
        MaxHeartRate.For(new Profile { Age = age }, measured: 0, Settings)
            .Should().Be(new MaxHeartRate { Value = expected, Source = MaxHeartRateSource.Estimated });
    }

    [Test]
    public void without_an_age_the_default_stands_in()
    {
        MaxHeartRate.For(Profile.Empty, measured: 0, Settings)
            .Should().Be(new MaxHeartRate { Value = Settings.DefaultMaxHeartRate, Source = MaxHeartRateSource.Default });
    }

    [Test]
    public void a_higher_measured_maximum_raises_it()
    {
        MaxHeartRate.For(new Profile { MaxHeartRateOverride = 170 }, measured: 176, Settings)
            .Should().Be(new MaxHeartRate { Value = 176, Source = MaxHeartRateSource.Measured });
    }

    [Test]
    public void the_measured_maximum_is_held_for_two_minutes()
    {
        Measured([Beats("hr", Start, 120, 150, 158, 170, 150, 120)], []).Should().Be(158);
    }

    [Test]
    public void a_maximum_measured_in_step_lock_minutes_does_not_count()
    {
        var walk = Beats("walk", Start, 150, 152, 151);

        Measured([walk], walk.Samples.Select(sample => Minutes.Of(sample.Time)).ToHashSet()).Should().Be(0);
    }

    [Test]
    public void filled_in_minutes_do_not_count()
    {
        Measured([Beats("a", Start, 150), Beats("b", Start.AddMinutes(2), 150)], []).Should().Be(0);
    }

    private static int Measured(IEnumerable<HeartRate> records, HashSet<DateTimeOffset> stepLock)
        => MaxHeartRate.Measured(HeartRateSeries.Build(records, Settings), stepLock, Settings);
}
