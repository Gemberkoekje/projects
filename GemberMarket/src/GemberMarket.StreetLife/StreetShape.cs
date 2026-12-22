namespace GemberMarket.StreetLife;

/// <summary>A road's cross-section as the world draws it, in metres from its centre line.</summary>
/// <param name="CarriageHalf">To the edge of the lanes.</param>
/// <param name="OuterHalf">To the kerb: beyond the bike lane, where there is one.</param>
/// <param name="PavementHalf">To the pavement's outer edge; no pavement when not beyond <paramref name="OuterHalf"/>.</param>
/// <param name="LaneWidth">The width of a lane.</param>
/// <param name="MaximumSpeed">The road's maximum speed, in km/h.</param>
/// <param name="Walked">Whether people walk its pavements: in town, not on the roads out through the fields.</param>
/// <param name="Driven">Whether anybody drives or cycles there: not where a parked van blocks the road.</param>
public readonly record struct StreetShape(float CarriageHalf, float OuterHalf, float PavementHalf, float LaneWidth, float MaximumSpeed, bool Walked, bool Driven);
