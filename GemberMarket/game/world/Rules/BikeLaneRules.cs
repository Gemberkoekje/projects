namespace GemberMarket.Presentation.World.Rules;

/// <summary>Red bike lanes along roads that have them.</summary>
internal sealed record BikeLaneRules
{
    /// <summary>Width of a bike lane, in metres.</summary>
    public required double Width { get; init; }

    /// <summary>Surface colour.</summary>
    public required string Colour { get; init; }
}
