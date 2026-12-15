using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>A vehicle in a scripted feed: it appears at <see cref="Start"/>, makes its moves one after another and disappears.</summary>
public sealed record FeedVehicle
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Livery { get; init; }

    /// <summary>When the first move begins.</summary>
    public required ClockTime Start { get; init; }

    /// <summary>The moves, back to back; each starts where the one before ended.</summary>
    public required IReadOnlyList<FeedMove> Moves { get; init; }
}
