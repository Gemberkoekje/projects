namespace GemberMarket.Presentation.World.Rules;

/// <summary>How one road type is built (kit/streets.json). Lengths in metres.</summary>
internal sealed record RoadRules
{
    /// <summary>Width of one lane, in metres.</summary>
    public required double LaneWidth { get; init; }

    /// <summary>Centre line to the outer edge of the pavement, where buildings start; 0 for no pavement.</summary>
    public required double HalfWidth { get; init; }

    /// <summary>The carriageway's colour: brick for old-town streets, asphalt for the rest.</summary>
    public required string Surface { get; init; }

    /// <summary>Whether a two-way road gets a dashed centre line.</summary>
    public required bool CentreLine { get; init; }

    /// <summary>What the carriageway is made of, as on a model (W3b): street bricks, or plaster for asphalt.</summary>
    public Finish Finish { get; init; } = Finish.Plaster;
}
