namespace GemberMarket.Presentation.World.Rules;

/// <summary>Trees, lamps and bollards: spacing in metres, chances per candidate spot, sizes, colours.</summary>
internal sealed record FurnitureRules
{
    /// <summary>Spacing of the trees along quays and the moat's banks.</summary>
    public required double QuayTreeSpacing { get; init; }

    /// <summary>Grid spacing of the garden trees inside the blocks.</summary>
    public required double GardenTreeSpacing { get; init; }

    /// <summary>Chance a garden grid point gets a tree.</summary>
    public required double GardenTreeChance { get; init; }

    /// <summary>Grid spacing of the park's trees.</summary>
    public required double ParkTreeSpacing { get; init; }

    /// <summary>Chance a park grid point gets a tree.</summary>
    public required double ParkTreeChance { get; init; }

    /// <summary>Grid spacing of the scattered trees in the meadows outside the built area.</summary>
    public required double MeadowTreeSpacing { get; init; }

    /// <summary>Chance a meadow grid point gets a tree.</summary>
    public required double MeadowTreeChance { get; init; }

    /// <summary>Height of a full-grown tree (quays, park, meadows).</summary>
    public required ValueRange TreeHeight { get; init; }

    /// <summary>Crown radius of a full-grown tree.</summary>
    public required ValueRange CrownRadius { get; init; }

    /// <summary>Garden trees inside the blocks are this much smaller.</summary>
    public required double GardenTreeScale { get; init; }

    /// <summary>Spacing of the street lamps along a street, alternating sides.</summary>
    public required double LampSpacing { get; init; }

    /// <summary>Spacing of the bollards along old-town kerbs.</summary>
    public required double BollardSpacing { get; init; }

    /// <summary>Crown colours; each tree picks one.</summary>
    public required IReadOnlyList<string> TreeGreens { get; init; }

    /// <summary>Trunk colour.</summary>
    public required string Trunk { get; init; }

    /// <summary>Lamp post colour.</summary>
    public required string Lamp { get; init; }

    /// <summary>Bollard colour.</summary>
    public required string Bollard { get; init; }
}
