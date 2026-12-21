namespace Zeef.application.Commands;

/// <summary>Search the trusted indexers for software or a game (the Zoeken page).</summary>
public sealed record SearchSoftware
{
    /// <summary>What to look for.</summary>
    public string Query { get; init; } = string.Empty;

    /// <summary>Software or games.</summary>
    public Category Category { get; init; }
}
