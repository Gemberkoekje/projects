namespace GemberMarket.Core.Events;

/// <summary>A line of income or cost in the day's money (BUILD_BRIEF §6.12).</summary>
public enum MoneyKind
{
    /// <summary>Not money.</summary>
    None = 0,

    /// <summary>Income: goods for the day's order, paid on delivery.</summary>
    Delivery,

    /// <summary>Income: early or extra goods, paid as they sell.</summary>
    Sales,

    /// <summary>Cost: depot stock, at the purchase price on arrival.</summary>
    DepotStock,

    /// <summary>Cost: kilometres driven, by power type.</summary>
    Distance,

    /// <summary>Cost: drivers' wages with the overtime premium.</summary>
    Wages,

    /// <summary>Cost: each vehicle's day rate, idle or not.</summary>
    DayRate,

    /// <summary>Cost: holding stock at the depot, per case-day.</summary>
    Holding,
}
