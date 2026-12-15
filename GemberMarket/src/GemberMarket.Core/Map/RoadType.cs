namespace GemberMarket.Core.Map;

/// <summary>The kind of road a segment is; sets its base speed, rush-hour curve and spread (BUILD_BRIEF §6.3).</summary>
public enum RoadType
{
    None = 0,
    Motorway,
    MainRoad,
    CityStreet,
    OldTown,
}
