using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>A half barrier of a level crossing: where whoever comes from that side has to stop, and when.</summary>
/// <param name="At">The middle of the lanes it closes.</param>
/// <param name="Forward">The way those lanes go.</param>
/// <param name="Half">Half the width of those lanes.</param>
/// <param name="IsClosed">Whether the lights flash, by the country's time in seconds.</param>
internal sealed record Barrier(Vector2 At, Vector2 Forward, float Half, Func<double, bool> IsClosed);
