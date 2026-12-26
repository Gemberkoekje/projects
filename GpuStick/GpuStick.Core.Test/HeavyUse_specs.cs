namespace GpuStick.Core.Test;

public sealed class HeavyUse_specs
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 26, 12, 00, 00, TimeSpan.FromHours(1));

    [Test]
    public void says_nothing_until_the_whole_span_is_measured()
    {
        var sut = new HeavyUse(TimeSpan.FromMinutes(2));

        Measure(sut, 0, 110, Program("Game", 90));
        sut.Averages().Should().BeEmpty();

        Measure(sut, 110, 120, Program("Game", 90));
        sut.Averages().Should().ContainSingle().Which.UsagePercent.Should().BeApproximately(90, 0.001);
    }

    [Test]
    public void averages_the_ups_and_downs()
    {
        var sut = new HeavyUse(TimeSpan.FromMinutes(2));
        Measure(sut, 0, 60, Program("Game", 100));
        Measure(sut, 60, 120, Program("Game", 20));

        sut.Averages().Single().UsagePercent.Should().BeApproximately(60, 0.001);
    }

    [Test]
    public void counts_a_short_measurement_for_less_than_a_long_one()
    {
        // Every second with the window open, every ten seconds with it closed.
        var sut = new HeavyUse(TimeSpan.FromSeconds(11));
        sut.Add(Noon, Noon.AddSeconds(1), [Program("Game", 100)]);
        sut.Add(Noon.AddSeconds(1), Noon.AddSeconds(11), [Program("Game", 1)]);

        sut.Averages().Single().UsagePercent.Should().BeApproximately(10, 0.001);
    }

    [Test]
    public void counts_the_time_a_program_was_not_there_as_nothing()
    {
        var sut = new HeavyUse(TimeSpan.FromMinutes(2));
        Measure(sut, 0, 90, Program("Other", 5));
        Measure(sut, 90, 120, Program("Game", 100));

        sut.Averages().Should().BeEquivalentTo([Program("Game", 25), Program("Other", 3.75)], o => o.WithStrictOrdering());
    }

    [Test]
    public void forgets_what_is_older_than_the_span()
    {
        var sut = new HeavyUse(TimeSpan.FromMinutes(2));
        Measure(sut, 0, 120, Program("Game", 100));
        Measure(sut, 120, 240, Program("Game", 10));

        sut.Averages().Single().UsagePercent.Should().BeApproximately(10, 0.001);
    }

    [Test]
    public void starts_again_after_a_pause()
    {
        var sut = new HeavyUse(TimeSpan.FromMinutes(2));
        Measure(sut, 0, 120, Program("Game", 100));
        sut.Clear();

        sut.Averages().Should().BeEmpty();
    }

    private static void Measure(HeavyUse sut, int from, int to, ProgramUsage program)
    {
        for (var second = from; second < to; second += 10)
        {
            sut.Add(Noon.AddSeconds(second), Noon.AddSeconds(second + 10), [program]);
        }
    }

    private static ProgramUsage Program(string name, double percent) => new() { Name = name, UsagePercent = percent, Memory = 0 };
}
