namespace GemberMarket.Presentation.World.Rules;

/// <summary>Where one store takes its goods in.</summary>
internal sealed record DeliveryPointRule
{
    /// <summary>The store's lot.</summary>
    public required string Lot { get; init; }

    /// <summary>Which kind of place it is.</summary>
    public required DeliveryPointKind Kind { get; init; }
}
