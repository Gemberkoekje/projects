using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The point a follow camera looks at (W3): it trails its target like a critically damped spring, so the
/// picture glides after a van instead of jerking with it, and never overshoots when the van stops.
/// </summary>
internal sealed class FollowCamera
{
    private Vector3 velocity;
    private bool started;

    /// <summary>The point looked at now.</summary>
    public Vector3 Position { get; private set; }

    /// <summary>Jumps straight to the target.</summary>
    public void Snap(Vector3 target)
    {
        Position = target;
        velocity = Vector3.Zero;
        started = true;
    }

    /// <summary>Moves towards the target over a step of real time; <paramref name="lag"/> is how far behind it trails, in seconds.</summary>
    public Vector3 Follow(Vector3 target, float dt, float lag)
    {
        if (!started || lag <= 0)
        {
            Snap(target);
            return Position;
        }

        var omega = 2 / lag;
        var x = Position - target;
        var temp = (velocity + (x * omega)) * dt;
        var decay = MathF.Exp(-omega * dt);
        velocity = (velocity - (temp * omega)) * decay;
        Position = target + ((x + temp) * decay);
        return Position;
    }
}
