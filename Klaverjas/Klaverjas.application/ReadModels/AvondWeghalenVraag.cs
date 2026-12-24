namespace Klaverjas.application.ReadModels;

/// <summary>The question before an evening is removed: what is on it, and what changes without it (D21).</summary>
public sealed record AvondWeghalenVraag
{
    /// <summary>The evening.</summary>
    public DateOnly Datum { get; init; }

    /// <summary>How many played (members, slapers and substitutes).</summary>
    public int Gespeeld { get; init; }

    /// <summary>Whether nobody has a single point: an evening entered by mistake.</summary>
    public bool ZonderPunten { get; init; }

    /// <summary>The next evening once this one is gone.</summary>
    public DateOnly VolgendeAvond { get; init; }

    /// <summary>Whether that is another evening than now.</summary>
    public bool VolgendeVerandert { get; init; }

    /// <summary>The latest evening once this one is gone; <see cref="DateOnly.MinValue"/> when none is left.</summary>
    public DateOnly LaatsteAvond { get; init; } = DateOnly.MinValue;

    /// <summary>Whether this is the latest evening, so the standings go back to an earlier one.</summary>
    public bool LaatsteVerandert { get; init; }
}
