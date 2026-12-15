namespace GemberMarket.Core.Content;

/// <summary>content/text/radio.json: how bulletins read in the feed. Placeholders in braces: {time}, {items}, {road}.</summary>
public sealed record RadioTextsFile
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>A whole bulletin: {time}, {items}.</summary>
    public required string Bulletin { get; init; }

    /// <summary>Joins the items.</summary>
    public required string Separator { get; init; }

    /// <summary>A bulletin with nothing to report: {time}.</summary>
    public required string Quiet { get; init; }

    /// <summary>An accident: {road}.</summary>
    public required string Accident { get; init; }

    /// <summary>Roadworks: {road}.</summary>
    public required string Roadworks { get; init; }

    /// <summary>A local event: {road}.</summary>
    public required string LocalEvent { get; init; }

    /// <summary>An incident that has cleared: {road}.</summary>
    public required string Cleared { get; init; }

    /// <summary>A jam: {road}.</summary>
    public required string Jam { get; init; }
}
