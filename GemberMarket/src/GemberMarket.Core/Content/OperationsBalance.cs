using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>Depot and store handling times (BUILD_BRIEF §6.6, §6.7).</summary>
public sealed record OperationsBalance
{
    /// <summary>When ordered depot stock arrives on its day.</summary>
    public required ClockTime DepotStockArrivesAt { get; init; }

    /// <summary>Minutes to load one roll cage at the depot.</summary>
    public required double LoadMinutesPerCage { get; init; }

    /// <summary>Minutes to unload one roll cage at a store.</summary>
    public required double UnloadMinutesPerCage { get; init; }

    /// <summary>Unloading takes this share of the time for a driver who knows the store.</summary>
    public required double KnownStoreUnloadFactor { get; init; }

    /// <summary>Kilometres of range an electric vehicle gains per hour at the depot (Q13).</summary>
    public required double ChargeKmPerHour { get; init; }

    /// <summary>Delay by one cause on the way to a stop below this is too small to name in the review.</summary>
    public required double MinDelayCauseSeconds { get; init; }
}
