namespace GemberMarket.StreetLife;

/// <summary>Where a scripted mover is at one moment. <c>default</c> is one that isn't in the streets.</summary>
/// <param name="Present">Whether it is in the streets.</param>
/// <param name="Rear">The middle of its rear end.</param>
/// <param name="Front">The middle of its front end.</param>
/// <param name="HalfWidth">Half its width.</param>
/// <param name="Speed">In m/s.</param>
/// <param name="ClearBehind">How much room it needs behind it, in metres: a van that is unloaded needs some.</param>
public readonly record struct ScriptedPose(bool Present, Vector2 Rear, Vector2 Front, float HalfWidth, float Speed, float ClearBehind)
{
    /// <summary>The distance from a point to its middle line.</summary>
    internal float DistanceTo(Vector2 point)
    {
        var along = Front - Rear;
        var length = along.LengthSquared();
        var t = length > 1e-6f ? Math.Clamp(Vector2.Dot(point - Rear, along) / length, 0, 1) : 0;
        return Vector2.Distance(point, Rear + (along * t));
    }
}
