using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// The open ground that goes with a house. Corners: at the house right and left as seen from the street, then far
/// left and far right.
/// </summary>
/// <param name="Key">A stable key for the yard's random choices.</param>
/// <param name="Index">The yard's number under that key.</param>
/// <param name="Outline">The four corners.</param>
/// <param name="Kind">What it is laid out as.</param>
/// <param name="Door">For a front garden: where its path starts, as a share of the front from the left.</param>
internal sealed record Yard(string Key, int Index, Vector2[] Outline, YardKind Kind, float Door = 0.5f);
