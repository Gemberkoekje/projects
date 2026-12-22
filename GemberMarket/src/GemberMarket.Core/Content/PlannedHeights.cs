using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>The ground's height on a grid, in metres above the sea (below zero in the sea and the polder); read it through <see cref="HeightGrid"/>.</summary>
public sealed record PlannedHeights
{
    /// <summary>Where the first sample of the first row lies.</summary>
    public required MapPoint Origin { get; init; }

    /// <summary>Metres between samples, east and south.</summary>
    public required double Step { get; init; }

    /// <summary>The rows from north to south, each from west to east.</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Rows { get; init; }
}
