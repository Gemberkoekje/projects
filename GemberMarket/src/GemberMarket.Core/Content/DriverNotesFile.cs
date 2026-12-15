namespace GemberMarket.Core.Content;

/// <summary>content/text/driverNotes.json: what drivers say about their road choice (BUILD_BRIEF §6.4). Placeholders in braces: {driver}, {road}, {minutes}, {reason}, {place}.</summary>
public sealed record DriverNotesFile
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The route the driver chose: {driver}, {road} (the road the trip spends longest on), {minutes}.</summary>
    public required string Via { get; init; }

    /// <summary>A change of route on the road: {driver}, {road} (the road avoided), {reason}.</summary>
    public required string Skipping { get; init; }

    /// <summary>A queue the driver didn't know of: {driver}, {road}, {reason}.</summary>
    public required string Queue { get; init; }

    /// <summary>No legal route left: {driver}, {place}.</summary>
    public required string Stuck { get; init; }

    /// <summary>The words that fill {reason}.</summary>
    public required NoteReasons Reasons { get; init; }
}
