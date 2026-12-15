namespace GemberMarket.Presentation.World.Rules;

/// <summary>Town gates where streets leave the old town. Lengths in metres.</summary>
internal sealed record GateRules
{
    /// <summary>Side of each square tower, in metres.</summary>
    public required double TowerSide { get; init; }

    /// <summary>Height of the towers to their cornice, in metres.</summary>
    public required double TowerHeight { get; init; }

    /// <summary>The height of a tower's spire above the tower.</summary>
    public required double Spire { get; init; }

    /// <summary>Clear height of the passage under the gatehouse.</summary>
    public required double PassageHeight { get; init; }

    /// <summary>The gatehouse's eaves.</summary>
    public required double BlockHeight { get; init; }

    /// <summary>The gate's depth along the street.</summary>
    public required double Depth { get; init; }

    /// <summary>Brick colour.</summary>
    public required string Brick { get; init; }

    /// <summary>Cornices, bands and window frames.</summary>
    public required string Stone { get; init; }

    /// <summary>Slate of the spires and the gatehouse roof.</summary>
    public required string Roof { get; init; }
}
