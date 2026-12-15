using GemberMarket.Core.Content;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>An area the world builds, cut to the built region.</summary>
/// <param name="Area">Its content record.</param>
/// <param name="Pieces">Its outline inside the region; usually one piece.</param>
internal sealed record SelectedArea(MapArea Area, List<Vector2[]> Pieces);
