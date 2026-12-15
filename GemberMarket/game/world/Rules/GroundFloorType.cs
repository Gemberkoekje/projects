namespace GemberMarket.Presentation.World.Rules;

/// <summary>What a building's ground floor shows the street.</summary>
internal enum GroundFloorType
{
    None = 0,

    /// <summary>A front door and windows.</summary>
    Door,

    /// <summary>A raised front door up a stone stoop, with basement windows (canal houses).</summary>
    StoopDoor,

    /// <summary>A shop window with a fascia, a door for the homes above and sometimes an awning.</summary>
    ShopFront,

    /// <summary>A front door beside a projecting bay window (terraces).</summary>
    BayWindow,

    /// <summary>The placeholder GemberMarket shop front in livery colours.</summary>
    Store,
}
