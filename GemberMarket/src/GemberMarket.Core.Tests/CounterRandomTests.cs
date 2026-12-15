using GemberMarket.Core.Game;

namespace GemberMarket.Core.Tests;

public sealed class CounterRandomTests
{
    [Fact]
    public void ADrawDependsOnlyOnItsKey()
    {
        var first = CounterRandom.Unit(42, RandomStream.TrafficVariation, 17, 33);
        _ = CounterRandom.Unit(42, RandomStream.Demand, 1, 2, 3);

        Assert.Equal(first, CounterRandom.Unit(42, RandomStream.TrafficVariation, 17, 33));
    }

    [Fact]
    public void EveryPartOfTheKeyChangesTheDraw()
    {
        var draw = CounterRandom.Hash(42, RandomStream.TrafficVariation, 1, 2, 3);

        Assert.NotEqual(draw, CounterRandom.Hash(43, RandomStream.TrafficVariation, 1, 2, 3));
        Assert.NotEqual(draw, CounterRandom.Hash(42, RandomStream.Demand, 1, 2, 3));
        Assert.NotEqual(draw, CounterRandom.Hash(42, RandomStream.TrafficVariation, 2, 2, 3));
        Assert.NotEqual(draw, CounterRandom.Hash(42, RandomStream.TrafficVariation, 1, 3, 3));
        Assert.NotEqual(draw, CounterRandom.Hash(42, RandomStream.TrafficVariation, 1, 2, 4));
        Assert.NotEqual(CounterRandom.Hash(42, RandomStream.TrafficVariation, 1, 2), CounterRandom.Hash(42, RandomStream.TrafficVariation, 2, 1));
    }

    [Fact]
    public void UnitDrawsAreSpreadEvenlyOverZeroToOne()
    {
        const int draws = 20_000;
        var buckets = new int[10];
        for (var i = 0; i < draws; i++)
        {
            var u = CounterRandom.Unit(1, RandomStream.TrafficVariation, i, i / 96);
            Assert.InRange(u, 0, 0.9999999999);
            buckets[(int)(u * 10)]++;
        }

        // Each bucket expects 2000 with a standard deviation of about 42; 250 is six of those.
        Assert.All(buckets, b => Assert.InRange(b, 1750, 2250));
    }

    [Fact]
    public void TheHashNeverChanges()
    {
        // Saved games and replays rely on a seed giving the same days in every version: pinned values.
        Assert.Equal(0x665702596C810151UL, CounterRandom.Hash(1, RandomStream.TrafficVariation, 2, 3, 4));
    }
}
