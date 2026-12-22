namespace GemberMarket.Presentation.World.Rules;

/// <summary>What the world needs to show a feed's deliveries, world/deliveries.json.</summary>
internal sealed record DeliveryRules
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The model for each livery in a feed, an id in kit/models.json.</summary>
    public required IReadOnlyDictionary<string, string> Liveries { get; init; }

    /// <summary>The depots' docks.</summary>
    public required IReadOnlyList<DockRule> Docks { get; init; }

    /// <summary>Where the stores take their goods in.</summary>
    public required IReadOnlyList<DeliveryPointRule> Stores { get; init; }

    /// <summary>Where a store takes its goods in; the front door when the file doesn't say.</summary>
    /// <param name="map">The map's id.</param>
    /// <param name="lot">The store's lot.</param>
    /// <returns>The rule.</returns>
    public DeliveryPointRule At(string map, string lot) =>
        Stores.FirstOrDefault(s => s.Map == map && s.Lot == lot) ?? new DeliveryPointRule { Map = map, Lot = lot, Kind = DeliveryPointKind.FrontDoor };
}
