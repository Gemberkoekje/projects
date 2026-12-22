namespace GemberMarket.Presentation.World.Rules;

/// <summary>Everything the world is built from besides the map: the building kit, the street rules, the models, the placements and the shots.</summary>
/// <param name="Buildings">kit/buildings.json.</param>
/// <param name="Streets">kit/streets.json.</param>
/// <param name="Models">kit/models.json.</param>
/// <param name="Placements">The size's placed models.</param>
/// <param name="Shots">The size's views.</param>
/// <param name="Country">What a stretch of country has besides its map; <see cref="CountryRule.None"/> for a town.</param>
internal sealed record Kit(BuildingRules Buildings, StreetRules Streets, ModelList Models, PlacementList Placements, ShotList Shots, CountryRule Country);
