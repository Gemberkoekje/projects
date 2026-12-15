using GemberMarket.Core.Fleet;

namespace GemberMarket.Core.Content;

/// <summary>The cost per kilometre of a power type.</summary>
public sealed record PowerCost
{
    /// <summary>Diesel or electric.</summary>
    public required PowerType Power { get; init; }

    /// <summary>Euros per kilometre.</summary>
    public required decimal Cost { get; init; }
}
