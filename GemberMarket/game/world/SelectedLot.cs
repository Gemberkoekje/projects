using GemberMarket.Core.Content;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>A lot the world builds.</summary>
/// <param name="Lot">Its content record.</param>
/// <param name="Polygon">Its outline on the map.</param>
internal sealed record SelectedLot(MapLot Lot, Vector2[] Polygon);
