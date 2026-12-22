namespace GemberMarket.StreetLife;

/// <summary>What moves through the streets.</summary>
public enum TravellerKind
{
    None = 0,

    /// <summary>A car.</summary>
    Car,

    /// <summary>Somebody on a bicycle.</summary>
    Cyclist,

    /// <summary>Somebody on foot, or two who walk together.</summary>
    Walker,
}
