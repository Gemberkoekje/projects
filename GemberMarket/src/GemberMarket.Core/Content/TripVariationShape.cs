namespace GemberMarket.Core.Content;

/// <summary>The right-skewed shape every road type's variation shares: the variation factor is 1 + spread × value(u) for a uniform draw u, value piecewise linear between the quantiles.</summary>
public sealed record TripVariationShape
{
    /// <summary>From p 0 to p 1, p rising and value never falling.</summary>
    public required IReadOnlyList<VariationQuantile> Quantiles { get; init; }
}
