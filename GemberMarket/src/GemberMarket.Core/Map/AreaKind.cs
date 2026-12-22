namespace GemberMarket.Core.Map;

/// <summary>What an area of the map is; Track W fills it by rules per kind.</summary>
public enum AreaKind
{
    None = 0,
    OldTown,
    Suburb,
    Village,
    Park,
    Water,
    BusinessPark,
    Rural,

    /// <summary>An open, paved square such as a market square: no buildings, no traffic across it.</summary>
    Square,

    /// <summary>Sand along the sea; the water starts at the edge it shares with a water area.</summary>
    Beach,

    /// <summary>Dunes: sand hills with grass on them, nothing built.</summary>
    Dunes,

    /// <summary>A paved yard on private ground, such as the one behind a store where vans unload.</summary>
    Yard,

    /// <summary>A car park.</summary>
    CarPark,
}
