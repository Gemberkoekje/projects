namespace GemberMarket.Presentation.World.Rules;

/// <summary>Where the street camera is, seen from what it looks at. Angles in degrees, distances in metres.</summary>
internal sealed record CameraLook
{
    /// <summary>The camera's turn: 0 looks north and −90 east, or, behind a vehicle, 0 looks the way it faces.</summary>
    public double Yaw { get; init; }

    /// <summary>How far the camera looks down.</summary>
    public double Pitch { get; init; }

    /// <summary>How far it is from the point it looks at.</summary>
    public double Distance { get; init; }

    /// <summary>Look this far ahead of the vehicle.</summary>
    public double Ahead { get; init; }

    /// <summary>Look this far to the left of the vehicle; negative is right.</summary>
    public double Left { get; init; }

    /// <summary>Look this high above the ground.</summary>
    public double Height { get; init; } = 1.2;
}
