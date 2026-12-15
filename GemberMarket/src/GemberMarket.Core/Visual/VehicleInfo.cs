namespace GemberMarket.Core.Visual;

/// <summary>What doesn't change between frames about a vehicle in the frame buffer.</summary>
/// <param name="Id">The vehicle's id.</param>
/// <param name="Name">What its label says, e.g. the driver's name.</param>
/// <param name="Livery">Which model and paint the world uses, e.g. "gemberMarketEVan".</param>
public sealed record VehicleInfo(string Id, string Name, string Livery);
