using GemberMarket.Core.Map;

namespace GemberMarket.Core.Tests;

/// <summary>The ground's height between the samples of a grid, and its height lines.</summary>
public sealed class HeightGridTests
{
    // Ground that rises 1 m for every 100 m east, on 5 × 4 samples 100 m apart.
    private static readonly HeightGrid Slope = new(new MapPoint(1000, 2000), 100, [.. Enumerable.Range(0, 4).Select(_ => new double[] { 0, 1, 2, 3, 4 })]);

    [Fact]
    public void ASampleKeepsItsHeight()
    {
        var grid = new HeightGrid(new MapPoint(0, 0), 10, [[1, 5, 2], [8, -3, 0], [4, 4, 9]]);

        Assert.Equal(-3, grid.HeightAt(new MapPoint(10, 10)), 9);
        Assert.Equal(9, grid.HeightAt(new MapPoint(20, 20)), 9);
    }

    [Fact]
    public void BetweenSamplesASlopeStaysASlope() =>
        Assert.Equal(1.5, Slope.HeightAt(new MapPoint(1150, 2130)), 9);

    [Fact]
    public void OutsideTheGridTheEdgeGoesOn() =>
        Assert.Equal(4, Slope.HeightAt(new MapPoint(9999, -50)), 9);

    [Fact]
    public void AHeightLineRunsWhereTheGroundHasThatHeight()
    {
        var line = Assert.Single(Slope.HeightLines(2.25, 50));

        Assert.Equal(7, line.Count);
        Assert.All(line, p => Assert.Equal(1225, p.X, 6));
        Assert.Equal(2000, line.Min(p => p.Y), 6);
        Assert.Equal(2300, line.Max(p => p.Y), 6);
    }

    [Fact]
    public void RoundAHilltopTheHeightLineCloses()
    {
        var hill = new HeightGrid(new MapPoint(0, 0), 100, [[0, 0, 0, 0, 0], [0, 4, 6, 4, 0], [0, 6, 9, 6, 0], [0, 4, 6, 4, 0], [0, 0, 0, 0, 0]]);

        var line = Assert.Single(hill.HeightLines(5, 25));

        Assert.True(line.Count > 8);
        Assert.Equal(line[0], line[^1]);
        Assert.All(line, p => Assert.InRange(hill.HeightAt(p), 4.8, 5.2));
        Assert.Empty(hill.HeightLines(20, 25));
    }

    [Fact]
    public void RowsAreAllAsLong() =>
        Assert.Throws<ArgumentException>(() => new HeightGrid(new MapPoint(0, 0), 10, [[1, 2], [1]]));
}
