namespace GemberMarket.Presentation.World.Rules;

/// <summary>Everything the world is built from besides the map: the building kit, the street rules and the shots.</summary>
/// <param name="Buildings">kit/buildings.json.</param>
/// <param name="Streets">kit/streets.json.</param>
/// <param name="Shots">shots.json.</param>
internal sealed record Kit(BuildingRules Buildings, StreetRules Streets, ShotList Shots);
