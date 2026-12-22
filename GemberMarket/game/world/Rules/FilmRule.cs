namespace GemberMarket.Presentation.World.Rules;

/// <summary>A film of a feed, world/films/&lt;id&gt;.json: which feed to play in which place, and the takes in order.</summary>
internal sealed record FilmRule
{
    /// <summary>The film's id, the same as its file name; for <c>--film</c>.</summary>
    public required string Id { get; init; }

    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>What the demo's button calls it.</summary>
    public required string Name { get; init; }

    /// <summary>The size of place it plays in, an id in world/sizes.json.</summary>
    public required string Size { get; init; }

    /// <summary>The scripted feed, world/feeds/&lt;feed&gt;.json.</summary>
    public required string Feed { get; init; }

    /// <summary>The vehicle the camera follows, by its id in the feed.</summary>
    public required string Vehicle { get; init; }

    /// <summary>The takes, in the order they are shown.</summary>
    public required IReadOnlyList<TakeRule> Takes { get; init; }
}
