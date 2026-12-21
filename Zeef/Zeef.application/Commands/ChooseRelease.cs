namespace Zeef.application.Commands;

/// <summary>"Downloaden": take a ranked result of a search.</summary>
public sealed record ChooseRelease
{
    /// <summary>The search.</summary>
    public Guid SearchId { get; init; }

    /// <summary>The result's place in the search's ranked list.</summary>
    public int Index { get; init; }
}
