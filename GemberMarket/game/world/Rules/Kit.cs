namespace GemberMarket.Presentation.World.Rules;

/// <summary>Everything the world is built from besides the map: the building kit, the street rules, the models, the placements and the shots.</summary>
/// <param name="Buildings">kit/buildings.json.</param>
/// <param name="Streets">kit/streets.json.</param>
/// <param name="Models">kit/models.json.</param>
/// <param name="Placements">placements.json.</param>
/// <param name="Shots">shots.json.</param>
internal sealed record Kit(BuildingRules Buildings, StreetRules Streets, ModelList Models, PlacementList Placements, ShotList Shots);
