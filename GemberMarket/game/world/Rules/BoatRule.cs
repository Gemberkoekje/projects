namespace GemberMarket.Presentation.World.Rules;

/// <summary>A ship that sails along a line, and at its end starts again at its beginning; times are as a train's.</summary>
internal sealed record BoatRule
{
    /// <summary>What it is.</summary>
    public required BoatKind Kind { get; init; }

    /// <summary>The line that its middle follows; one that ends where it starts is a round trip.</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Line { get; init; }

    /// <summary>Where along the line it is at that time.</summary>
    public required double At { get; init; }

    /// <summary>The time.</summary>
    public required double Time { get; init; }

    /// <summary>Its speed, in m/s.</summary>
    public required double Speed { get; init; }
}
