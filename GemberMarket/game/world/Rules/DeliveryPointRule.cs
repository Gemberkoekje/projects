namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// Where one store takes its goods in. What lies behind the store is measured from the middle of its back wall: along
/// it, to the right as seen from behind, and away from it.
/// </summary>
internal sealed record DeliveryPointRule
{
    /// <summary>The map the store is on.</summary>
    public required string Map { get; init; }

    /// <summary>The store's lot.</summary>
    public required string Lot { get; init; }

    /// <summary>Which kind of place it is.</summary>
    public required DeliveryPointKind Kind { get; init; }

    /// <summary>The middle of the roller door, along the back wall. Not for a front door.</summary>
    public double Door { get; init; }

    /// <summary>Where the van's middle stands while it is unloaded, [along, away]. Empty for a front door.</summary>
    public IReadOnlyList<double> Van { get; init; } = [];

    /// <summary>The way the van looks then, in degrees: 0 straight away from the wall, positive to the right as seen from behind.</summary>
    public double Facing { get; init; }

    /// <summary>The middles of the docks for trucks, along the back wall; only at a loading area.</summary>
    public IReadOnlyList<double> Docks { get; init; } = [];
}
