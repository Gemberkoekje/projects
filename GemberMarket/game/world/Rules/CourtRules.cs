namespace GemberMarket.Presentation.World.Rules;

/// <summary>What fills the old town's blocks behind the street fronts (kit/buildings.json). Lengths in metres.</summary>
internal sealed record CourtRules
{
    /// <summary>Depth of the paved yard behind a shop or canal house.</summary>
    public required ValueRange YardDepth { get; init; }

    /// <summary>Chance of a lower wing at the back of a house, in its yard.</summary>
    public required double AnnexChance { get; init; }

    /// <summary>Depth of such a wing.</summary>
    public required ValueRange AnnexDepth { get; init; }

    /// <summary>Chance of a back house beyond a yard, where the block has room.</summary>
    public required double BackHouseChance { get; init; }

    /// <summary>Depth of a back house.</summary>
    public required ValueRange BackHouseDepth { get; init; }

    /// <summary>At most this many back houses behind one another.</summary>
    public required int Rows { get; init; }
}
