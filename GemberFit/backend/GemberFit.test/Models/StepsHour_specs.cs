namespace GemberFit.test.Models;

public sealed class StepsHour_specs
{
    [Test]
    public void an_hour_is_kept_in_UTC_and_named_after_its_start()
    {
        var hour = StepsHour.Create(Fixtures.Morning, Fixtures.Hour(Fixtures.Morning).Minutes, Fixtures.Morning);

        hour.IsValid.Should().BeTrue();
        hour.Value.Id.Should().Be("2026-12-05T08:00Z");
        hour.Value.Start.Offset.Should().Be(TimeSpan.Zero);
        hour.Value.Start.Should().Be(Fixtures.Morning);
    }

    [Test]
    public void an_hour_starts_on_a_whole_hour()
    {
        var halfPast = Fixtures.Morning.AddMinutes(30);

        StepsHour.Create(halfPast, Fixtures.Hour(halfPast).Minutes, Fixtures.Morning).IsValid.Should().BeFalse();
    }

    [TestCase(0)]
    [TestCase(59)]
    [TestCase(61)]
    public void an_hour_has_exactly_60_minutes(int minutes)
    {
        StepsHour.Create(Fixtures.Morning, new int[minutes], Fixtures.Morning).IsValid.Should().BeFalse();
    }

    [Test]
    public void a_minute_never_has_negative_steps()
    {
        var minutes = new int[StepsHour.MinutesPerHour];
        minutes[12] = -1;

        StepsHour.Create(Fixtures.Morning, minutes, Fixtures.Morning).IsValid.Should().BeFalse();
    }

    [Test]
    public void the_last_step_ends_with_the_last_minute_that_has_steps()
    {
        var minutes = new int[StepsHour.MinutesPerHour];
        minutes[3] = 20;
        minutes[40] = 95;

        StepsHour.Create(Fixtures.Morning, minutes, Fixtures.Morning).Value.LastStepEnd().Should().Be(Fixtures.Morning.AddMinutes(41));
    }

    [Test]
    public void an_hour_without_steps_ends_where_it_starts()
    {
        StepsHour.Create(Fixtures.Morning, new int[StepsHour.MinutesPerHour], Fixtures.Morning).Value.LastStepEnd().Should().Be(Fixtures.Morning);
    }
}
