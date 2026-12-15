using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The street camera: pitched down at the town like the design canvas, with a depth-of-field band around the
/// point it looks at, so the near and far parts of the picture blur like a tilt-shift photograph of a model.
/// The band is measured in multiples of the distance to that point, so it holds from street to overview.
/// </summary>
public partial class StreetCamera : Camera3D
{
    /// <summary>Things nearer than this share of the focus distance start to blur.</summary>
    [Export]
    public float NearBlurStart { get; set; } = 0.9f;

    /// <summary>Over this share of the focus distance the near blur grows to full.</summary>
    [Export]
    public float NearBlurRamp { get; set; } = 0.14f;

    /// <summary>Things further than this share of the focus distance start to blur.</summary>
    [Export]
    public float FarBlurStart { get; set; } = 1.08f;

    /// <summary>Over this share of the focus distance the far blur grows to full.</summary>
    [Export]
    public float FarBlurRamp { get; set; } = 0.3f;

    /// <summary>The distance from the camera to the point it looks at, in metres.</summary>
    public float FocusDistance { get; private set; }

    /// <summary>Looks at <paramref name="target"/> from <paramref name="distance"/> metres away.</summary>
    /// <param name="target">The point in the middle of the picture, in focus.</param>
    /// <param name="yaw">The camera's turn in degrees; 0 looks north, −90 east.</param>
    /// <param name="pitch">How far the camera looks down, in degrees.</param>
    /// <param name="distance">How far the camera is from the target, in metres.</param>
    public void Frame(Vector3 target, float yaw, float pitch, float distance)
    {
        Basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(-pitch), Mathf.DegToRad(yaw), 0));
        Position = target + (Basis.Z * distance);
        FocusDistance = distance;
        Near = Math.Clamp(distance * 0.01f, 0.1f, 2f);
        Far = (distance * 4) + 800;
        if (Attributes is CameraAttributesPractical practical)
        {
            practical.DofBlurNearDistance = distance * NearBlurStart;
            practical.DofBlurNearTransition = distance * NearBlurRamp;
            practical.DofBlurFarDistance = distance * FarBlurStart;
            practical.DofBlurFarTransition = distance * FarBlurRamp;
        }
    }
}
