namespace GemberMarket.Core.Content;

/// <summary>One point of the variation shape.</summary>
public sealed record VariationQuantile
{
    /// <summary>The probability, 0 to 1.</summary>
    public required double P { get; init; }

    /// <summary>The shape's value there, in units of the road type's spread.</summary>
    public required double Value { get; init; }
}
