namespace GemberMarket.Core.Content;

/// <summary>
/// A scripted feed, game/world/feeds/&lt;id&gt;.json: a short script of vehicle moves and segment traffic
/// that fills the frame buffer without the simulation, so Track W can build and test the world on its own
/// (BUILD_BRIEF §2, §5.7). Times are times of day on the first day.
/// </summary>
public sealed record FeedScript
{
    /// <summary>Equals the file name without .json.</summary>
    public required string Id { get; init; }

    /// <summary>The id of the map the moves run on.</summary>
    public required string Map { get; init; }

    public bool Placeholder { get; init; }

    /// <summary>Whether the script repeats, from its first start to its last end.</summary>
    public bool Loop { get; init; }

    public IReadOnlyList<FeedVehicle> Vehicles { get; init; } = [];

    public IReadOnlyList<FeedTraffic> Traffic { get; init; } = [];
}
