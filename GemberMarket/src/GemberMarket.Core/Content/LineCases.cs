namespace GemberMarket.Core.Content;

/// <summary>A number of cases of one line.</summary>
public sealed record LineCases
{
    /// <summary>The line's id.</summary>
    public required string Line { get; init; }

    /// <summary>The cases.</summary>
    public required int Cases { get; init; }
}
