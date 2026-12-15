namespace GemberMarket.Core.Goods;

/// <summary>How goods are transported and stored (GDD Goods, cold chain and suppliers). The MVP has two.</summary>
public enum TemperatureClass
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Kept at room temperature: cola, crisps, toilet paper.</summary>
    Ambient,

    /// <summary>Kept cold: milk, yoghurt. Spoils after its shelf life.</summary>
    Chilled,
}
