using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The street camera: pitched down at the town like the design canvas, with the lens of a tilt-shift photograph of a
/// model. The plane that is sharp leans towards the camera, so only a strip of the ground is sharp and everything above
/// and below it in the picture blurs. The strip lies round the point in focus and is measured in shares of the distance
/// to it, so it holds from street to overview.
/// </summary>
public partial class StreetCamera : Camera3D
{
    /// <summary>How far one can see beyond four times the focus distance, in metres; further in the open country.</summary>
    public float Sight { get; set; } = 800;

    /// <summary>The distance from the camera to the point it looks at, in metres.</summary>
    public float FocusDistance { get; private set; }

    /// <summary>Looks at <paramref name="target"/> from <paramref name="distance"/> metres away, and focuses on it.</summary>
    /// <param name="target">The point in the middle of the picture.</param>
    /// <param name="yaw">The camera's turn in degrees; 0 looks north, −90 east.</param>
    /// <param name="pitch">How far the camera looks down, in degrees.</param>
    /// <param name="distance">How far the camera is from the target, in metres.</param>
    public void Frame(Vector3 target, float yaw, float pitch, float distance)
    {
        Basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(-pitch), Mathf.DegToRad(yaw), 0));
        Position = target + (Basis.Z * distance);
        FocusDistance = distance;
        Near = Math.Clamp(distance * 0.01f, 0.1f, 2f);
        Far = (distance * 4) + Sight;
        FocusOn(target);
    }

    /// <summary>Focuses on something else than the middle of the picture, such as the vehicle a film follows.</summary>
    /// <param name="point">The point to focus on, in front of the camera.</param>
    public void FocusOn(Vector3 point)
    {
        var there = Transform.AffineInverse() * point;
        var depth = Math.Max(0.1f, -there.Z);
        if (GetNode<MeshInstance3D>("Lens").MaterialOverride is ShaderMaterial lens)
        {
            lens.SetShaderParameter("focus", depth);
            lens.SetShaderParameter("focus_slope", there.Y / depth);
        }
    }
}
