using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class StepLock_specs
{
    private static readonly DateTimeOffset Start = At(Saturday, 10);

    [Test]
    public void three_minutes_in_a_row_near_the_cadence_are_flagged()
    {
        var locked = Find([100, 112, 108, 111, 100], [0, 110, 110, 110, 0]);

        locked.Should().BeEquivalentTo([Minutes.Of(Start.AddMinutes(1)), Minutes.Of(Start.AddMinutes(2)), Minutes.Of(Start.AddMinutes(3))]);
    }

    [Test]
    public void two_minutes_in_a_row_are_not_enough()
    {
        Find([100, 108, 112, 125], [110, 110, 110, 110]).Should().BeEmpty();
    }

    [Test]
    public void a_minute_without_steps_breaks_the_run()
    {
        Find([110, 110, 110, 110, 110], [110, 110, 0, 110, 110]).Should().BeEmpty();
    }

    [Test]
    public void fewer_than_90_steps_a_minute_is_never_a_lock()
    {
        Find([88, 88, 88, 88], [88, 88, 88, 88]).Should().BeEmpty();
    }

    private static HashSet<DateTimeOffset> Find(int[] bpm, int[] steps)
        => StepLock.Find(HeartRateSeries.Build([Beats("hr", Start, bpm)], Settings), StepCounts.Build(Steps(Start, steps)), Settings);
}
