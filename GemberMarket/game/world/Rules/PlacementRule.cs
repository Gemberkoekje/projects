namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// One model placed where it stands still (world/placements.json), for screenshots until W3 drives vans and
/// roll cages from the scripted feed. Either on a segment (a point along its centre line, moved sideways) or on
/// a lot (its middle, moved towards its street and along its front). Distances in metres, angles in degrees.
/// </summary>
internal sealed record PlacementRule
{
    /// <summary>Unique within the file; shots can look at a placement by it.</summary>
    public required string Id { get; init; }

    /// <summary>The model's id in kit/models.json.</summary>
    public required string Model { get; init; }

    /// <summary>Stand on this segment (exactly one of segment and lot).</summary>
    public string Segment { get; init; } = "";

    /// <summary>Where along the segment, 0 at its start node and 1 at its end.</summary>
    public double At { get; init; } = 0.5;

    /// <summary>Stand on this lot (exactly one of segment and lot).</summary>
    public string Lot { get; init; } = "";

    /// <summary>On a segment, metres to the right of its direction (negative: left); on a lot, metres from its middle towards its street.</summary>
    public double Offset { get; init; }

    /// <summary>On a lot, metres along its front, to the right as seen from the street.</summary>
    public double Along { get; init; }

    /// <summary>
    /// The model's turn, clockwise seen from above: on a segment from facing along its direction, on a lot
    /// from facing its street.
    /// </summary>
    public double Turn { get; init; }

    /// <summary>For a model with rear doors (the e-van): how far they stand open, 0–260°.</summary>
    public double Doors { get; init; }

    /// <summary>For a roll cage: what it carries; required for roll cages, not allowed otherwise.</summary>
    public CargoLoad Load { get; init; }

    /// <summary>Stands in for something a scripted feed drives or carries: out of sight while a feed plays.</summary>
    public bool StandIn { get; init; }

    /// <summary>On a lot: pave the whole lot in this colour, like a yard (empty: leave it).</summary>
    public string Pave { get; init; } = "";
}
