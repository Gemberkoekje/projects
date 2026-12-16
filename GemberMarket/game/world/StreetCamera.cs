using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The street camera: pitched down at the town like the design canvas, and focused on the point it looks at
/// like a macro photograph of a model layout (W3b). The depth of field is the thin lens's, through
/// <see cref="CameraAttributesPhysical"/>: the camera is treated as if the town were a model at
/// 1 : <see cref="ModelScale"/>, so the blur grows with how far a thing is in front of or behind the subject, as a real
/// lens's does, rather than in a fixed band of the picture. Like a photographer, the lens opens up for wider views
/// (<see cref="ApertureOpening"/>), so a view of the whole town still looks like a model and a close-up isn't mush.
/// The f-numbers are in Godot's terms: its physical camera blurs less than a real lens at the same f-number.
/// </summary>
public partial class StreetCamera : Camera3D
{
    // The height of the sensor CameraAttributesPhysical assumes (a 36 × 24 mm frame), in millimetres.
    private const float SensorHeight = 24;

    /// <summary>The scale of the model the town is photographed as: 87 for H0.</summary>
    [Export]
    public float ModelScale { get; set; } = 87;

    /// <summary>The f-number at <see cref="ReferenceDistance"/>; smaller is a shallower depth of field.</summary>
    [Export]
    public float FNumber { get; set; } = 2;

    /// <summary>The distance to the subject, in the town's metres, at which the lens is at <see cref="FNumber"/>.</summary>
    [Export]
    public float ReferenceDistance { get; set; } = 50;

    /// <summary>
    /// How the f-number follows the distance to the subject: it is <see cref="FNumber"/> times
    /// (<see cref="ReferenceDistance"/> / distance) to this power; 0 keeps one aperture for every view.
    /// </summary>
    [Export]
    public float ApertureOpening { get; set; } = 0.6f;

    /// <summary>The vertical field of view in degrees; the lens's focal length follows from it.</summary>
    [Export]
    public float FieldOfView { get; set; } = 32;

    /// <summary>The distance from the camera to the point it looks at, in metres.</summary>
    public float FocusDistance { get; private set; }

    /// <summary>Looks at <paramref name="target"/> from <paramref name="distance"/> metres away, focused on it.</summary>
    /// <param name="target">The point in the middle of the picture, in focus.</param>
    /// <param name="yaw">The camera's turn in degrees; 0 looks north, −90 east.</param>
    /// <param name="pitch">How far the camera looks down, in degrees.</param>
    /// <param name="distance">How far the camera is from the target, in metres.</param>
    public void Frame(Vector3 target, float yaw, float pitch, float distance)
    {
        Basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(-pitch), Mathf.DegToRad(yaw), 0));
        Position = target + (Basis.Z * distance);
        FocusDistance = distance;
        var near = Math.Clamp(distance * 0.01f, 0.1f, 2f);
        var far = (distance * 4) + 800;
        if (Attributes is CameraAttributesPhysical lens)
        {
            // The focal length that gives the field of view on the 24 mm frame; the f-number that gives, at the
            // town's full size, the blur the model would have at its own size: the thin lens's blur scales with
            // f² / (N (u − f)), so N is scaled by the ratio of the model's (u − f) to the town's.
            var focal = SensorHeight / 2 / MathF.Tan(Mathf.DegToRad(FieldOfView) / 2);
            var town = (distance * 1000) - focal;
            var model = Math.Max((distance * 1000 / ModelScale) - focal, focal * 0.25f);
            lens.FrustumFocalLength = focal;
            lens.FrustumFocusDistance = distance;
            lens.FrustumNear = near;
            lens.FrustumFar = far;
            var fNumber = FNumber * MathF.Pow(ReferenceDistance / Math.Max(distance, 1), ApertureOpening);
            lens.ExposureAperture = fNumber * model / town;
        }
        else
        {
            Fov = FieldOfView;
            Near = near;
            Far = far;
        }
    }
}
