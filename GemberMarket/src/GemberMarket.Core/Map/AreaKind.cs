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
}
