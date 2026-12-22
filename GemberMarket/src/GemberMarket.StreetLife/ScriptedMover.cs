namespace GemberMarket.StreetLife;

/// <summary>
/// Something in the streets whose moves are fixed beforehand: a vehicle of the simulation, or its driver on foot.
/// Everybody else gives way to it, because it can't give way to them.
/// </summary>
/// <param name="poseAt">Where it is at a moment.</param>
/// <param name="onFoot">Whether it is somebody on foot, who only matters to the people on the pavement.</param>
public sealed class ScriptedMover(Func<double, ScriptedPose> poseAt, bool onFoot)
{
    private readonly Dictionary<int, ScriptedPose> known = [];

    /// <summary>Whether it is somebody on foot.</summary>
    public bool OnFoot { get; } = onFoot;

    /// <summary>Where it is at a moment, to the nearest step.</summary>
    internal ScriptedPose At(double time)
    {
        var step = (int)Math.Round(time / TownLife.Step);
        if (!known.TryGetValue(step, out var pose))
        {
            known[step] = pose = poseAt(step * TownLife.Step);
        }

        return pose;
    }
}
