namespace GemberMarket.Core.Goods;

/// <summary>What a batch of stock is, which decides who pays for it and who is blamed when it spoils (BUILD_BRIEF §6.6).</summary>
internal enum BatchKind
{
    None = 0,

    /// <summary>The chain's stock, at the depot or on a van.</summary>
    Depot,

    /// <summary>In a store for the order of its day: paid on delivery.</summary>
    Ordered,

    /// <summary>In a store a day before its order's day: paid as it sells.</summary>
    Early,

    /// <summary>In a store beyond any order: paid as it sells.</summary>
    Extra,
}
