namespace GemberMarket.Presentation.World.Rules;

/// <summary>How the camera follows during a take.</summary>
internal enum TakeCamera
{
    None = 0,

    /// <summary>Moves along with the vehicle; yaw is a compass direction, so the picture doesn't turn in a bend.</summary>
    Along,

    /// <summary>Behind the vehicle; yaw is counted from the way it faces, so the camera turns with it.</summary>
    Behind,

    /// <summary>Stands somewhere and turns to keep the vehicle in the middle.</summary>
    Standing,

    /// <summary>Looks at a place, whatever the vehicle does.</summary>
    Place,
}
