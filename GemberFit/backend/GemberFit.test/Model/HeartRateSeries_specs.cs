using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class HeartRateSeries_specs
{
    private static readonly DateTimeOffset Start = At(Saturday, 10);

    [Test]
    public void samples_below_35_and_above_220_are_dropped()
    {
        var series = HeartRateSeries.Build([Beats("hr", Start, 34, 70, 221)], Settings);

        series.MeasuredMinutes.Should().Equal(Minutes.Of(Start.AddMinutes(1)));
    }

    [Test]
    public void a_minute_counts_once_across_apps()
    {
        var series = HeartRateSeries.Build([Beats("band", Start, 70), Beats("old-workout", Start, 80)], Settings);

        series.TryGet(Minutes.Of(Start), out var bpm).Should().BeTrue();
        bpm.Should().Be(75);
        series.Count.Should().Be(1);
    }

    [Test]
    public void a_spike_far_from_the_median_of_its_neighbours_is_dropped()
    {
        var series = HeartRateSeries.Build([Beats("hr", Start, 60, 62, 61, 140, 63, 62)], Settings);

        series.IsMeasured(Minutes.Of(Start.AddMinutes(3))).Should().BeFalse();
        series.TryGet(Minutes.Of(Start.AddMinutes(3)), out var filled).Should().BeTrue();
        filled.Should().Be(62);
    }

    [Test]
    public void a_steep_but_steady_rise_is_no_spike()
    {
        var series = HeartRateSeries.Build([Beats("hr", Start, 70, 80, 90, 100, 110, 120, 130)], Settings);

        series.MeasuredMinutes.Should().HaveCount(7);
    }

    [Test]
    public void of_two_minutes_far_apart_neither_is_a_spike()
    {
        var series = HeartRateSeries.Build([Beats("hr", Start, 72, 131)], Settings);

        series.MeasuredMinutes.Should().HaveCount(2);
    }

    [Test]
    public void a_lone_minute_is_kept()
    {
        var series = HeartRateSeries.Build([Beats("hr", Start, 150)], Settings);

        series.IsMeasured(Minutes.Of(Start)).Should().BeTrue();
    }

    [Test]
    public void gaps_of_up_to_15_minutes_are_filled_in()
    {
        var series = HeartRateSeries.Build([Beats("a", Start, 60), Beats("b", Start.AddMinutes(16), 92)], Settings);

        series.Count.Should().Be(17);
        series.TryGet(Minutes.Of(Start.AddMinutes(4)), out var bpm).Should().BeTrue();
        bpm.Should().Be(68);
    }

    [Test]
    public void a_longer_gap_has_no_coverage()
    {
        var series = HeartRateSeries.Build([Beats("a", Start, 60), Beats("b", Start.AddMinutes(17), 92)], Settings);

        series.Count.Should().Be(2);
        series.TryGet(Minutes.Of(Start.AddMinutes(8)), out _).Should().BeFalse();
    }
}
