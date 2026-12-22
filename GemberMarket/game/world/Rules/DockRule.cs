namespace GemberMarket.Presentation.World.Rules;

/// <summary>Where a vehicle stands at a depot before a feed has it on the road, and its way across the yard.</summary>
internal sealed record DockRule
{
    /// <summary>The map the depot is on.</summary>
    public required string Map { get; init; }

    /// <summary>The depot's lot. Vehicles whose feed starts on the segment it faces come from this dock.</summary>
    public required string Lot { get; init; }

    /// <summary>
    /// Points from the dock to the street, each [along, offset] in metres from the lot's middle: along its front, to
    /// the right as seen from the street, and out towards its street.
    /// </summary>
    public required IReadOnlyList<IReadOnlyList<double>> Way { get; init; }
}
