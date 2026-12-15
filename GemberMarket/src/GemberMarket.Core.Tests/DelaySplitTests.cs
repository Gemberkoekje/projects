using GemberMarket.Core.Causes;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Tests;

public sealed class DelaySplitTests
{
    [Fact]
    public void SharesOfTheSameCauseAndIncidentMerge()
    {
        var split = default(DelaySplit);
        split.Add(CauseKind.RushHour, "", 60);
        split.Add(CauseKind.Accident, "a", 30);
        split.Add(CauseKind.RushHour, "", 15);
        split.Add(CauseKind.Accident, "b", 10);

        Assert.Equal(3, split.Count);
        Assert.Equal(75, split.SecondsOf(CauseKind.RushHour));
        Assert.Equal(40, split.SecondsOf(CauseKind.Accident));
        Assert.Equal(115, split.Total);
    }

    [Fact]
    public void AddingASplitAddsEachShare()
    {
        var a = default(DelaySplit);
        a.Add(CauseKind.RushHour, "", 60);
        var b = default(DelaySplit);
        b.Add(CauseKind.RushHour, "", 40);
        b.Add(CauseKind.TripVariation, "", -5);

        a.Add(b);

        Assert.Equal(2, a.Count);
        Assert.Equal(95, a.Total);
    }

    [Fact]
    public void RecauseMovesAnIncidentsSharesToAnotherCause()
    {
        var split = default(DelaySplit);
        split.Add(CauseKind.RushHour, "", 60);
        split.Add(CauseKind.Accident, "a", 30);
        split.Add(CauseKind.Accident, "b", 20);

        split.Recause("a", CauseKind.DriverUninformed);

        Assert.Equal(20, split.SecondsOf(CauseKind.Accident));
        Assert.Equal(30, split.SecondsOf(CauseKind.DriverUninformed));
        Assert.Equal(110, split.Total);
        Assert.Equal("a", Enumerable.Range(0, split.Count).Select(i => split[i]).Single(s => s.Cause == CauseKind.DriverUninformed).IncidentId);
    }

    [Fact]
    public void ASplitHoldsAFixedNumberOfShares()
    {
        var split = default(DelaySplit);
        for (var i = 0; i < DelaySplit.Capacity; i++)
        {
            split.Add(CauseKind.Accident, $"incident-{i}", 1);
        }

        Assert.Throws<InvalidOperationException>(() => split.Add(CauseKind.Accident, "one-too-many", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => split[DelaySplit.Capacity]);
    }
}
