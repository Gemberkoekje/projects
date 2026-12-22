using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>A model that stands somewhere in the streets, so that people can walk and drive round it.</summary>
/// <param name="At">Its middle on the map.</param>
/// <param name="Forward">The unit direction it faces.</param>
/// <param name="Length">Its length in metres.</param>
/// <param name="Width">Its width in metres.</param>
/// <param name="StandIn">Whether it goes out of sight while a feed plays.</param>
internal readonly record struct StandingModel(Vector2 At, Vector2 Forward, float Length, float Width, bool StandIn)
{
    /// <summary>The distance from a point to its side, at least 0.</summary>
    public float DistanceTo(Vector2 point)
    {
        var from = point - At;
        var along = Math.Max(0, Math.Abs(from.Dot(Forward)) - (Length / 2));
        var across = Math.Max(0, Math.Abs(from.Cross(Forward)) - (Width / 2));
        return new Vector2(along, across).Length();
    }
}
