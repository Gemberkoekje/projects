using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class Trimp_specs
{
    [TestCase(65)]
    [TestCase(96)]
    public void a_minute_below_30_percent_of_the_reserve_adds_nothing(double bpm)
    {
        Trimp.PerMinute(bpm, rest: 59, max: 185, Settings).Should().Be(0);
    }

    [Test]
    public void a_minute_from_the_floor_up_follows_banister()
    {
        // r = (122 - 59) / (185 - 59) = 0.5
        Trimp.PerMinute(122, rest: 59, max: 185, Settings).Should().BeApproximately(0.5 * 0.64 * Math.Exp(0.96), 1e-12);
    }

    [Test]
    public void the_reserve_stops_at_the_maximum()
    {
        Trimp.PerMinute(200, rest: 59, max: 185, Settings).Should().Be(Trimp.PerMinute(185, rest: 59, max: 185, Settings));
    }

    [Test]
    public void a_maximum_at_or_below_rest_adds_nothing()
    {
        Trimp.PerMinute(120, rest: 60, max: 60, Settings).Should().Be(0);
    }

    [Test]
    public void a_15_minute_session_at_115_bpm_adds_about_10()
    {
        (15 * Trimp.PerMinute(115, rest: 59, max: 185, Settings)).Should().BeApproximately(10, 1);
    }
}
