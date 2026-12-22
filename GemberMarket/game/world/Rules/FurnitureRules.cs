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

    /// <summary>Crown colours of the few trees that stand out: blossom, russet, yellow-green.</summary>
    public required IReadOnlyList<string> TreeAccents { get; init; }

    /// <summary>Chance a tree takes one of the accents.</summary>
    public required double AccentChance { get; init; }

    /// <summary>Chance a tree in the park, a garden or the meadows is a tall, dark evergreen.</summary>
    public required double ConiferChance { get; init; }

    /// <summary>Crown colour of the evergreens.</summary>
    public required string Conifer { get; init; }

    /// <summary>Grid spacing of the clumps of bushes on open grass.</summary>
    public required double BushSpacing { get; init; }

    /// <summary>Chance a grid point gets a clump.</summary>
    public required double BushChance { get; init; }

    /// <summary>Trunk colour.</summary>
    public required string Trunk { get; init; }

    /// <summary>Lamp post colour.</summary>
    public required string Lamp { get; init; }

    /// <summary>Bollard colour.</summary>
    public required string Bollard { get; init; }
}
