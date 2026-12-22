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
}
