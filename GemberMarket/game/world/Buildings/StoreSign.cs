using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>Lettering the kit asks for on a fascia: the world adds it as a Label3D.</summary>
/// <param name="Position">The middle of the lettering.</param>
/// <param name="Normal">The way the lettering faces.</param>
/// <param name="Text">The words.</param>
/// <param name="Colour">The lettering's colour.</param>
/// <param name="Height">The lettering's height in metres.</param>
internal sealed record StoreSign(Vector3 Position, Vector3 Normal, string Text, Color Colour, float Height);
