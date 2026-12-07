using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class Readiness_specs
{
    [Test]
    public void without_a_buffer_readiness_is_60()
    {
        Readiness.Of(buffer: 0, fatigue: 0, restingHeartRate: 0, restingBaseline: 59, sleepMinutes: 0, Settings).Should().Be(60);
    }

    [Test]
    public void form_relative_to_the_buffer_moves_it()
    {
        // 60 + 80 × (20 - 25) / 20 = 40
        Readiness.Of(buffer: 20, fatigue: 25, restingHeartRate: 0, restingBaseline: 59, sleepMinutes: 0, Settings).Should().Be(40);
    }

    [Test]
    public void it_stays_between_0_and_100()
    {
        Readiness.Of(buffer: 20, fatigue: 0, restingHeartRate: 0, restingBaseline: 59, sleepMinutes: 0, Settings).Should().Be(100);
        Readiness.Of(buffer: 10, fatigue: 40, restingHeartRate: 0, restingBaseline: 59, sleepMinutes: 0, Settings).Should().Be(0);
    }

    [TestCase(63.9, 60)]
    [TestCase(64, 50)]
    [TestCase(66.9, 50)]
    [TestCase(67, 40)]
    public void a_raised_resting_heart_rate_costs_10_or_20(double resting, int expected)
    {
        Readiness.Of(buffer: 20, fatigue: 20, resting, restingBaseline: 59, sleepMinutes: 480, Settings).Should().Be(expected);
    }

    [Test]
    public void a_night_under_6_hours_costs_10()
    {
        Readiness.Of(buffer: 20, fatigue: 20, restingHeartRate: 59, restingBaseline: 59, sleepMinutes: 359, Settings).Should().Be(50);
        Readiness.Of(buffer: 20, fatigue: 20, restingHeartRate: 59, restingBaseline: 59, sleepMinutes: 360, Settings).Should().Be(60);
    }

    [Test]
    public void a_day_without_a_night_is_no_short_night()
    {
        Readiness.Of(buffer: 20, fatigue: 20, restingHeartRate: 0, restingBaseline: 59, sleepMinutes: 0, Settings).Should().Be(60);
    }
}
