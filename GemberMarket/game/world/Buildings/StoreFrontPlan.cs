using GemberMarket.Presentation.World.Geometry;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// A store's ground floor, which the building kit leaves to the store-front modules
/// (<see cref="StoreFrontBuilder"/>).
/// </summary>
/// <param name="LotId">The store's lot.</param>
/// <param name="Frame">The facade: origin at its bottom-left corner seen from the street, n out towards the street.</param>
/// <param name="Width">The facade's width in metres.</param>
/// <param name="Height">The ground floor's height in metres.</param>
/// <param name="Mirrored">Whether the building is mirrored: the door sits right of the middle and the hanging sign at the right end.</param>
internal sealed record StoreFrontPlan(string LotId, FacadeFrame Frame, float Width, float Height, bool Mirrored);
