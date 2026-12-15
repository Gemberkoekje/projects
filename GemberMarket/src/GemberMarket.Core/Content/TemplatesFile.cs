namespace GemberMarket.Core.Content;

/// <summary>A text file of named templates, such as <c>text/causes.json</c>; the keys the game needs are checked on load.</summary>
public sealed record TemplatesFile
{
    /// <summary>True while the content is a placeholder written by Claude Code.</summary>
    public bool Placeholder { get; init; }

    /// <summary>Templates by key, with <c>{token}</c> places the game fills.</summary>
    public required IReadOnlyDictionary<string, string> Templates { get; init; }
}
