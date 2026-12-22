namespace GemberMarket.Presentation.World.Rules;

/// <summary>How a big bridge is built.</summary>
internal enum BigBridgeKind
{
    None = 0,

    /// <summary>A concrete deck on piers.</summary>
    Concrete,

    /// <summary>A concrete deck on piers, and over the river a steel arch that the deck hangs from.</summary>
    SteelArch,
}
