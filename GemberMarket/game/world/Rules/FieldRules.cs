namespace GemberMarket.Presentation.World.Rules;

/// <summary>The polder round the town: long fields between ditches. Lengths in metres.</summary>
internal sealed record FieldRules
{
    /// <summary>Width of a field, across its rows.</summary>
    public required double Width { get; init; }

    /// <summary>Length of a field, along its rows.</summary>
    public required double Length { get; init; }

    /// <summary>Width of the ditches between fields.</summary>
    public required double Ditch { get; init; }

    /// <summary>Colour of the ditches.</summary>
    public required string DitchColour { get; init; }

    /// <summary>How far round the town they reach.</summary>
    public required double Reach { get; init; }

    /// <summary>Chance a field is grass rather than a crop.</summary>
    public required double GrassChance { get; init; }

    /// <summary>Grass colours.</summary>
    public required IReadOnlyList<string> Grass { get; init; }

    /// <summary>Crop colours, flowering bulbs included.</summary>
    public required IReadOnlyList<string> Crops { get; init; }

    /// <summary>Chance a grass field has cows.</summary>
    public required double CowChance { get; init; }

    /// <summary>Chance of a farm on a grass field.</summary>
    public required double FarmChance { get; init; }

    /// <summary>Chance a ditch has a row of trees along it.</summary>
    public required double TreeRowChance { get; init; }
}
