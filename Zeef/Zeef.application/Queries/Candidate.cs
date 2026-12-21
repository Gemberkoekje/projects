namespace Zeef.application.Queries;

/// <summary>A result of a stored search that can still be chosen: the next try after a rejected one.</summary>
public sealed record Candidate
{
    /// <summary>The search it is in.</summary>
    public required Guid SearchId { get; init; }

    /// <summary>Its place in the search's accepted results.</summary>
    public required int Index { get; init; }

    /// <summary>The result itself.</summary>
    public required RankedRelease Release { get; init; }
}
