namespace GemberMarket.Core.Content;

/// <summary><c>stores.json</c>: every store site's store.</summary>
public sealed record StoresFile
{
    /// <summary>True while the content is a placeholder written by Claude Code.</summary>
    public bool Placeholder { get; init; }

    /// <summary>Every store.</summary>
    public required IReadOnlyList<StoreEntry> Stores { get; init; }
}
