using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>Where a store's front has its door, for the living street's deliveries (W3).</summary>
/// <param name="LotId">The store's lot.</param>
/// <param name="Position">The middle of the doorway at the facade, on the map.</param>
/// <param name="Out">The unit direction out of the door, towards the street.</param>
internal sealed record StoreDoor(string LotId, Vector2 Position, Vector2 Out);
