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
}
