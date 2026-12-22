namespace GemberMarket.Presentation.World.Rules;

/// <summary>An orchard: rows of small trees in blossom. Lengths in metres.</summary>
internal sealed record OrchardRule
{
    /// <summary>Its middle.</summary>
    public required IReadOnlyList<double> At { get; init; }

    /// <summary>How far it is turned, in degrees.</summary>
    public required double Turn { get; init; }

    /// <summary>Its width, across the rows.</summary>
    public required double Width { get; init; }

    /// <summary>Its length, along the rows.</summary>
    public required double Length { get; init; }
}
