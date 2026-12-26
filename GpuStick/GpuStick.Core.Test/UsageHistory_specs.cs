namespace GpuStick.Core.Test;

public sealed class UsageHistory_specs
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 26, 12, 00, 00, TimeSpan.FromHours(1));

    [Test]
    public void starts_empty() => new UsageHistory(TimeSpan.FromMinutes(5)).Points(Noon).Should().BeEmpty();

    [Test]
    public void runs_from_five_minutes_ago_to_now()
    {
        var sut = new UsageHistory(TimeSpan.FromMinutes(5));
        sut.Add(Noon, 0);
        sut.Add(Noon.AddMinutes(2.5), 50);
        sut.Add(Noon.AddMinutes(5), 100);

        sut.Points(Noon.AddMinutes(5)).Should().Equal(new UsagePoint(0, 0), new UsagePoint(0.5, 0.5), new UsagePoint(1, 1));
    }

    [Test]
    public void forgets_what_is_older()
    {
        var sut = new UsageHistory(TimeSpan.FromMinutes(5));
        sut.Add(Noon, 90);
        sut.Add(Noon.AddMinutes(6), 10);

        sut.Points(Noon.AddMinutes(6)).Should().Equal(new UsagePoint(1, 0.1));
    }

    [Test]
    public void shows_nothing_after_a_long_sleep()
    {
        var sut = new UsageHistory(TimeSpan.FromMinutes(5));
        sut.Add(Noon, 90);

        sut.Points(Noon.AddHours(8)).Should().BeEmpty();
    }
}
