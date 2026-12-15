namespace GemberMarket.Presentation.World.Rules;

/// <summary>Painted lines: dashed centre lines and bike-lane edges.</summary>
internal sealed record MarkingRules
{
    /// <summary>Paint colour.</summary>
    public required string Colour { get; init; }

    /// <summary>Line width, in metres.</summary>
    public required double Width { get; init; }

    /// <summary>Length of a dash, in metres.</summary>
    public required double Dash { get; init; }

    /// <summary>Gap between dashes, in metres.</summary>
    public required double Gap { get; init; }
}
