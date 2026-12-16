namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// A sun for one screenshot view (world/shots.json), in place of the scene's own: a check that the look holds
/// under another light, such as a low evening sun (W3b). Angles in degrees; the colour is "#RRGGBB" in sRGB.
/// </summary>
internal sealed record SunRule
{
    /// <summary>The sun's height above the horizon, 2–90°.</summary>
    public required double Elevation { get; init; }

    /// <summary>The sun's turn, as the scene's sun node is turned about the vertical (its Y rotation).</summary>
    public required double Turn { get; init; }

    /// <summary>The sunlight's colour.</summary>
    public required string Colour { get; init; }

    /// <summary>The sunlight's energy, as the scene's sun node's light energy.</summary>
    public required double Energy { get; init; }
}
