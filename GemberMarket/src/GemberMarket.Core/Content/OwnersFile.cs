namespace GemberMarket.Core.Content;

/// <summary><c>owners.json</c>: the franchise owners.</summary>
public sealed record OwnersFile
{
    /// <summary>True while the content is a placeholder written by Claude Code.</summary>
    public bool Placeholder { get; init; }

    /// <summary>Every owner.</summary>
    public required IReadOnlyList<OwnerEntry> Owners { get; init; }
}
