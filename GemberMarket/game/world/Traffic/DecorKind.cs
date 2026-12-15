namespace GemberMarket.Presentation.World.Traffic;

/// <summary>What a road user in the decorative traffic is.</summary>
internal enum DecorKind
{
    None = 0,

    /// <summary>A car: drives on carriageways.</summary>
    Car,

    /// <summary>A cyclist: rides on bike lanes, or on the carriageway's right where there are none.</summary>
    Bike,

    /// <summary>A vehicle from the scripted feed: placed by the feed, never moved by the decoration.</summary>
    Feed,
}
