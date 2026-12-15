namespace GemberMarket.Core.Content;

/// <summary>How demand is drawn (BUILD_BRIEF §6.5).</summary>
public sealed record DemandBalance
{
    /// <summary>Demand per weekday, Monday first: seven factors.</summary>
    public required IReadOnlyList<double> WeekdayFactors { get; init; }

    /// <summary>How busy each time of day is; within a store's opening hours it is scaled to sum to one day's demand.</summary>
    public required IReadOnlyList<CurvePoint> DayProfile { get; init; }

    /// <summary>Each block's demand varies by up to this share either way.</summary>
    public required double Noise { get; init; }

    /// <summary>Extra stock of a line may cover at most this many days of its forecast (Q19).</summary>
    public required double ExtraStockCapDays { get; init; }
}
