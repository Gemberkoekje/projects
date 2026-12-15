namespace GemberMarket.Core.Content;

/// <summary>The {reason} of a note, by what the driver is avoiding.</summary>
public sealed record NoteReasons
{
    /// <summary>For a jam.</summary>
    public required string Jam { get; init; }

    /// <summary>For an accident.</summary>
    public required string Accident { get; init; }

    /// <summary>For roadworks.</summary>
    public required string Roadworks { get; init; }

    /// <summary>For a local event.</summary>
    public required string LocalEvent { get; init; }
}
