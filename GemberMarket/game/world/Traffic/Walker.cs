using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>One person on a pavement in the living street (<see cref="Pedestrians"/>).</summary>
internal sealed class Walker
{
    /// <summary>The pavement path they walk (−1 while crossing a corner to the next).</summary>
    public int Path { get; set; }

    /// <summary>How far along the path they are, in metres.</summary>
    public float Along { get; set; }

    /// <summary>Whether they walk the path's way or against it.</summary>
    public bool Forward { get; set; }

    /// <summary>Where across the pavement they keep, from −1 (one edge of the walking band) to 1 (the other).</summary>
    public float Across { get; set; }

    /// <summary>Their walking speed in m/s.</summary>
    public float Speed { get; set; }

    /// <summary>Their stride's phase in radians.</summary>
    public float Phase { get; set; }

    /// <summary>How far they walk before they turn round.</summary>
    public float Turn { get; set; }

    /// <summary>How far they have walked since they last turned.</summary>
    public float Walked { get; set; }

    /// <summary>Shirt, trousers, skin and hair colour indices.</summary>
    public (int Shirt, int Trousers, int Skin, int Hair) Clothes { get; init; }

    /// <summary>Round a corner: where they set out from.</summary>
    public Vector2 CornerFrom { get; set; }

    /// <summary>Round a corner: where they are going.</summary>
    public Vector2 CornerTo { get; set; }

    /// <summary>Round a corner: the path they join, and whether they walk it forwards.</summary>
    public (int Path, bool Forward) Joins { get; set; }

    /// <summary>Where they are on the map.</summary>
    public Vector2 Position { get; set; }

    /// <summary>The way they face on the map.</summary>
    public Vector2 Facing { get; set; }
}
