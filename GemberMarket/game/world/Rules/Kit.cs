namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// Everything the world is built from besides the map: the building kit, the street rules, the models, the
/// placements, the shots, the decorative traffic and the living street.
/// </summary>
/// <param name="Buildings">kit/buildings.json.</param>
/// <param name="Streets">kit/streets.json.</param>
/// <param name="Models">kit/models.json.</param>
/// <param name="Placements">placements.json.</param>
/// <param name="Shots">shots.json.</param>
/// <param name="Traffic">kit/traffic.json.</param>
/// <param name="Street">street.json.</param>
internal sealed record Kit(BuildingRules Buildings, StreetRules Streets, ModelList Models, PlacementList Placements, ShotList Shots, TrafficRules Traffic, LivingStreetRules Street);
