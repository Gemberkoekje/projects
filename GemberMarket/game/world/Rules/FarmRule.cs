namespace GemberMarket.Presentation.World.Rules;

/// <summary>A farm.</summary>
internal sealed record FarmRule
{
    /// <summary>The middle of the house.</summary>
    public required IReadOnlyList<double> At { get; init; }

    /// <summary>How far it is turned, in degrees.</summary>
    public required double Turn { get; init; }

    /// <summary>How it is built.</summary>
    public required FarmKind Kind { get; init; }
}
