namespace GemberMarket.Core.Map;

/// <summary>What a planned site between the places is to become.</summary>
public enum PlannedSiteKind
{
    None = 0,
    Airport,

    /// <summary>A port or factories.</summary>
    Industry,
    Mall,
    Greenhouses,
}
