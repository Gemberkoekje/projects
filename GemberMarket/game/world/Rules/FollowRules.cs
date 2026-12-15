namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// The follow camera (world/street.json): which feed vehicle it rides along with and how it looks at it. Like the
/// design canvas's street view it keeps a fixed turn and pitch and slides along with the van.
/// </summary>
internal sealed record FollowRules
{
    /// <summary>The feed vehicle's id.</summary>
    public required string Vehicle { get; init; }

    /// <summary>The camera's turn in degrees; 0 looks north, −90 east.</summary>
    public required double Yaw { get; init; }

    /// <summary>How far the camera looks down, in degrees.</summary>
    public required double Pitch { get; init; }

    /// <summary>Distance from the camera to the van, in metres.</summary>
    public required double Distance { get; init; }

    /// <summary>How long the camera takes to catch up with the van, in real seconds.</summary>
    public required double Lag { get; init; }

    /// <summary>How far ahead the camera looks, in game seconds of the van's speed.</summary>
    public required double Lead { get; init; }
}
