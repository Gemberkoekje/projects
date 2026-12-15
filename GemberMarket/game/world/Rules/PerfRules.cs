namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// The frame-time run (world/street.json, --perf, BUILD_BRIEF §9.8): a fixed camera path through the screenshot
/// views named here, a fixed number of frames, with the living street running at a fixed step per frame, so every
/// run draws the same pictures and runs can be compared.
/// </summary>
internal sealed record PerfRules
{
    /// <summary>The time of day the run starts, "HH:mm:ss".</summary>
    public required string Start { get; init; }

    /// <summary>Frames to draw and time.</summary>
    public required int Frames { get; init; }

    /// <summary>Frames drawn first and not counted, while the pipeline warms up.</summary>
    public required int WarmUpFrames { get; init; }

    /// <summary>Game seconds the street moves per frame.</summary>
    public required double StepPerFrame { get; init; }

    /// <summary>The views (ids in shots.json) the camera flies through, in order.</summary>
    public required IReadOnlyList<string> Views { get; init; }
}
