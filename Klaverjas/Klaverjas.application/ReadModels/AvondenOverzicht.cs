namespace Klaverjas.application.ReadModels;

/// <summary>The Avonden screen: the next evening, then every evening of the season (newest first).</summary>
public sealed record AvondenOverzicht
{
    /// <summary>The next evening to enter.</summary>
    public DateOnly VolgendeAvond { get; init; }

    /// <summary>Whether the next evening has been prepared (cards and tables).</summary>
    public bool VolgendeVoorbereid { get; init; }

    /// <summary>Whether the next evening is today or has been, so its results can be entered (D21).</summary>
    public bool VolgendeKanIngevuld { get; init; }

    /// <summary>Whether the next evening starts a new season, whose standings begin at 0.</summary>
    public bool VolgendeBegintSeizoen { get; init; }

    /// <summary>The season's entered evenings and evenings without play, newest first.</summary>
    public IReadOnlyList<AvondRegel> Regels { get; init; } = [];

    /// <summary>The latest evening in the standings online; <see cref="DateOnly.MinValue"/> when nothing is online.</summary>
    public DateOnly OnlineTot { get; init; } = DateOnly.MinValue;

    /// <summary>When the standings went online (UTC).</summary>
    public DateTime OnlineSinds { get; init; } = DateTime.MinValue;

    /// <summary>Whether the standings changed after they were put online.</summary>
    public bool OnlineGewijzigd { get; init; }

    /// <summary>The evenings Dad took out and can put back, newest first (D21).</summary>
    public IReadOnlyList<WeggehaaldeRegel> Weggehaald { get; init; } = [];

    /// <summary>
    /// The latest evening the players still see although it was taken out; <see cref="DateOnly.MinValue"/>
    /// when there is none. It lasts until Dad puts the standings online again.
    /// </summary>
    public DateOnly NogOnline { get; init; } = DateOnly.MinValue;

    /// <summary>The evenings whose standings were mailed to the members (not just a test mail).</summary>
    public IReadOnlyCollection<DateOnly> Gemaild { get; init; } = [];

    /// <summary>Whether an evening's results are in the standings online.</summary>
    /// <param name="datum">The evening.</param>
    /// <returns><see langword="true"/> up to the latest evening online, within its season.</returns>
    public bool IsOnline(DateOnly datum) => OnlineTot != DateOnly.MinValue && datum <= OnlineTot && datum.Year == OnlineTot.Year;
}

/// <summary>One line of the Avonden screen.</summary>
public sealed record AvondRegel
{
    /// <summary>The date.</summary>
    public DateOnly Datum { get; init; }

    /// <summary>How many played (members, slapers and substitutes).</summary>
    public int Gespeeld { get; init; }

    /// <summary>How many sat out a round.</summary>
    public int Slapers { get; init; }

    /// <summary>Why there is no play; empty for an entered evening.</summary>
    public string GeenSpeelavond { get; init; } = string.Empty;

    /// <summary>Whether this is an evening without play.</summary>
    public bool IsGeenSpeelavond => GeenSpeelavond.Length > 0;
}

/// <summary>One line under "Weggehaalde avonden" (D21).</summary>
public sealed record WeggehaaldeRegel
{
    /// <summary>The date.</summary>
    public DateOnly Datum { get; init; }

    /// <summary>How many played (members, slapers and substitutes).</summary>
    public int Gespeeld { get; init; }

    /// <summary>When it was taken out (UTC).</summary>
    public DateTime WeggehaaldOp { get; init; }
}
