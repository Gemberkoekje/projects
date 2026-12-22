using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>One tree. Lengths in metres.</summary>
/// <param name="At">Where its trunk stands.</param>
/// <param name="Ground">The height of the ground there.</param>
/// <param name="Height">Its height.</param>
/// <param name="Crown">Its crown's radius.</param>
/// <param name="Turn">How far it is turned, in radians.</param>
/// <param name="Green">Its crown's colour.</param>
/// <param name="Shape">Its crown's shape: <see cref="TreeMeshes.Crowns"/> for an evergreen, less for a broad one.</param>
/// <param name="Deep">Whether it stands deep in a wood, where only its top shows and a simpler crown will do.</param>
internal readonly record struct Tree(Vector2 At, float Ground, float Height, float Crown, float Turn, Color Green, int Shape, bool Deep);
