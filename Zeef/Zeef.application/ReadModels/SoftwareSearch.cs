namespace Zeef.application.ReadModels;

/// <summary>One search on the Zoeken page and what sieve 2 made of it.</summary>
public sealed record SoftwareSearch
{
    /// <summary>The search's id: "Downloaden" names a result by this and its place.</summary>
    public Guid Id { get; init; }

    /// <summary>What was searched for.</summary>
    public string Query { get; init; } = string.Empty;

    /// <summary>Software or games.</summary>
    public Category Category { get; init; }

    /// <summary>When (UTC).</summary>
    public DateTime When { get; init; }

    /// <summary>The ranked results, best first.</summary>
    public IReadOnlyList<RankedRelease> Accepted { get; init; } = [];

    /// <summary>The rejected results, with their reasons.</summary>
    public IReadOnlyList<RejectedRelease> Rejected { get; init; } = [];

    /// <summary>Indexers that failed to answer, so an empty list isn't mistaken for "nothing exists".</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>How many indexers were asked.</summary>
    public int Searched { get; init; }
}
