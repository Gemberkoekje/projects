namespace GemberMarket.Core.Goods;

/// <summary>What drives demand above its usual level (BUILD_BRIEF §6.5); all count as <c>DemandSpike</c> causes.</summary>
public enum DemandEventKind
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Hot weather: drinks sell more.</summary>
    Heatwave,

    /// <summary>A holiday such as Sinterklaas or Christmas.</summary>
    Holiday,

    /// <summary>Payday at the end of the month.</summary>
    Payday,

    /// <summary>A marketing promotion, such as buy one get one free.</summary>
    Promotion,
}
