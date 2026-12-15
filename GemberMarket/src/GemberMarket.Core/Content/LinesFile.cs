namespace GemberMarket.Core.Content;

/// <summary><c>lines.json</c>: the product lines.</summary>
public sealed record LinesFile
{
    /// <summary>True while the content is a placeholder written by Claude Code.</summary>
    public bool Placeholder { get; init; }

    /// <summary>Every line.</summary>
    public required IReadOnlyList<LineEntry> Lines { get; init; }
}
