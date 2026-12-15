namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// The short film for the designer (world/street.json, --capture): the follow camera from a time of day, at its
/// own pace, for a number of frames; Godot's Movie Maker writes the frames.
/// </summary>
internal sealed record CaptureRules
{
    /// <summary>The time of day the film starts, "HH:mm:ss".</summary>
    public required string Start { get; init; }

    /// <summary>The film's length in real seconds.</summary>
    public required double Seconds { get; init; }

    /// <summary>Game seconds per real second while filming.</summary>
    public required double Pace { get; init; }

    /// <summary>Frames per real second; pass the same number to Godot's --fixed-fps.</summary>
    public required int Fps { get; init; }

    /// <summary>The follow camera's distance while filming, in metres.</summary>
    public required double Distance { get; init; }
}
