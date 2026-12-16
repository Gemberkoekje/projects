namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// One view for screenshot mode (world/shots.json): what to look at, by the id of a site, an area, a segment, a
/// placement or a feed vehicle (exactly one), the street camera's yaw, pitch and distance, and the time of day the
/// living street is shown at. Angles in degrees, distances in metres.
/// </summary>
internal sealed record ShotRule
{
    /// <summary>The image's file name without .png.</summary>
    public required string Id { get; init; }

    /// <summary>Look at this site's lot, between its middle and its street.</summary>
    public string Site { get; init; } = "";

    /// <summary>Look at the middle of this area.</summary>
    public string Area { get; init; } = "";

    /// <summary>Look at a point along this segment (see At).</summary>
    public string Segment { get; init; } = "";

    /// <summary>Where along the segment, 0 at its start node and 1 at its end.</summary>
    public double At { get; init; } = 0.5;

    /// <summary>Look at a model placed by world/placements.json, by its id.</summary>
    public string Placement { get; init; } = "";

    /// <summary>Look at a vehicle of the scripted feed, by its id, where it is at <see cref="Time"/>.</summary>
    public string Vehicle { get; init; } = "";

    /// <summary>The time of day, "HH:mm:ss"; empty for world/street.json's shot time.</summary>
    public string Time { get; init; } = "";

    /// <summary>The camera's turn in degrees; 0 looks north, −90 east.</summary>
    public required double Yaw { get; init; }

    /// <summary>How far the camera looks down, in degrees.</summary>
    public required double Pitch { get; init; }

    /// <summary>Distance from the camera to the point, in metres.</summary>
    public required double Distance { get; init; }

    /// <summary>A sun for this view only; empty (elevation 0) for the scene's own sun.</summary>
    public SunRule Sun { get; init; } = new() { Elevation = 0, Turn = 0, Colour = "#FFFFFF", Energy = 0 };
}
