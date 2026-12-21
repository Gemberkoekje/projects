namespace Zeef.WebApp.Pages.Shared;

/// <summary>One accepted search result, as <c>_Resultaat.cshtml</c> draws it.</summary>
public sealed record Resultaat
{
    /// <summary>The stored search it is in.</summary>
    public required Guid Zoekopdracht { get; init; }

    /// <summary>Its place in the search's accepted results.</summary>
    public required int Index { get; init; }

    /// <summary>The ranked release.</summary>
    public required RankedRelease Release { get; init; }

    /// <summary>Now, for the age.</summary>
    public required DateTime Nu { get; init; }
}
