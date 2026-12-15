namespace Klaverjas.core.Standen;

/// <summary>
/// Every evening of the season as the players see it on "Alle uitslagen" (Dad, 2026-12-08): each
/// player's points and pits per evening, so anyone can check that old scores stay as they were. What
/// "Zet de stand online" puts online is one of these, frozen with the month's standings (D2).
/// </summary>
/// <remarks>
/// A record of its own rather than a wider <see cref="StandWeergave"/>: the fingerprint of the
/// standings already online is the serialized <see cref="StandWeergave"/>, and a new property there
/// would make every page put online before it look changed.
/// </remarks>
public sealed record SeizoenWeergave
{
    /// <summary>The season.</summary>
    public int Jaar { get; init; }

    /// <summary>The club days from the season's first entered evening to its latest, perhaps without play.</summary>
    public IReadOnlyList<Kolom> Kolommen { get; init; } = [];

    /// <summary>
    /// The members in the standings, by surname as in Dad's own member list (a phone picks a name from
    /// it). The grid shows them by total: <see cref="LedenOpPunten"/> and <see cref="LedenOpPitten"/>.
    /// </summary>
    public IReadOnlyList<SeizoenRegel> Leden { get; init; } = [];

    /// <summary>The substitutes who played an evening this season, by surname; never ranked (R4).</summary>
    public IReadOnlyList<SeizoenRegel> Invallers { get; init; } = [];

    /// <summary>Whether there is nothing to show: no evening yet, or standings put online before this page existed.</summary>
    public bool IsLeeg => Kolommen.Count == 0;

    /// <summary>
    /// The members for the points sheet (Dad, 2026-12-14): most season points first, equal points by
    /// surname, as the standings rank them.
    /// </summary>
    /// <returns>The members, highest total first.</returns>
    /// <remarks>
    /// Methods rather than properties, and sorted when shown rather than when put online: a stored or
    /// serialized property would change the fingerprint and make the standings online look changed.
    /// </remarks>
    public IReadOnlyList<SeizoenRegel> LedenOpPunten() => OpTotaal(r => r.Punten);

    /// <summary>The members for the pits sheet: most season pits first, equal pits by surname.</summary>
    /// <returns>The members, most pits first.</returns>
    public IReadOnlyList<SeizoenRegel> LedenOpPitten() => OpTotaal(r => r.Pitten);

    /// <summary>Builds every evening of the season from the computed standings.</summary>
    /// <param name="stand">The standings.</param>
    /// <param name="instellingen">The play day and the evenings without play.</param>
    /// <returns>The season as shown; empty when the season has no evening yet.</returns>
    public static SeizoenWeergave Van(Stand stand, Instellingen instellingen)
    {
        ArgumentNullException.ThrowIfNull(stand);
        ArgumentNullException.ThrowIfNull(instellingen);

        if (stand.IsLeeg)
        {
            return new SeizoenWeergave { Jaar = stand.Jaar };
        }

        var eerste = stand.Avonden.Min();
        var laatste = stand.LaatsteAvond;

        // The club days of every month from the first evening's to the latest's, without the ones
        // before the first evening or after the latest, plus any evening entered on another day.
        var dagen = Enumerable.Range(eerste.Month, laatste.Month - eerste.Month + 1)
            .SelectMany(maand => Kalender.Speeldagen(laatste.Year, maand, instellingen.Speeldag))
            .Where(d => d >= eerste && d <= laatste)
            .Concat(stand.Avonden)
            .Distinct()
            .Order()
            .ToList();

        var kolommen = dagen.Select(d => new Kolom
        {
            Datum = d,
            Vrij = instellingen.GeenSpeelavonden.Where(g => g.Datum == d).Select(g => g.Reden).FirstOrDefault() ?? string.Empty,
            IsGespeeld = stand.Avonden.Contains(d),
            PittenTotaal = stand.WeekTotalenPitten.TryGetValue(d, out var totaal) ? totaal : 0,
        }).ToList();

        return new SeizoenWeergave
        {
            Jaar = stand.Jaar,
            Kolommen = kolommen,
            Leden = [.. stand.Punten.Select(r => Regel(r, dagen)).OrderBy(r => r.Naam, StandBerekening.NaamVolgorde)],
            Invallers = [
                .. stand.Invallers
                .Where(r => dagen.Exists(d => !r.Op(d).IsLeeg))
                .Select(r => Regel(r, dagen))
                .OrderBy(r => r.Naam, StandBerekening.NaamVolgorde),
            ],
        };
    }

    private List<SeizoenRegel> OpTotaal(Func<SeizoenRegel, int> totaal)
        => [.. Leden.OrderByDescending(totaal).ThenBy(r => r.Naam, StandBerekening.NaamVolgorde)];

    private static SeizoenRegel Regel(StandRegel regel, List<DateOnly> dagen) => new SeizoenRegel
    {
        SpelerId = regel.Speler.Id,
        Naam = regel.Speler.Naam,
        Punten = regel.Totaal,
        Pitten = regel.Pitten,
        Cellen = [.. dagen.Select(regel.Op).Select(c => new SeizoenCel { Status = c.Status, Punten = c.Punten, Pitten = c.Pitten, Plaats = c.AvondPlaats })],
    };
}

/// <summary>One player's season: a cell per evening.</summary>
public sealed record SeizoenRegel
{
    /// <summary>Whose row, so a phone can show one player. An identity, no personal detail.</summary>
    public Guid SpelerId { get; init; }

    /// <summary>The full name, as on the standings (D5).</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>The season's points, as in the standings.</summary>
    public int Punten { get; init; }

    /// <summary>The season's pits.</summary>
    public int Pitten { get; init; }

    /// <summary>One cell per column of <see cref="SeizoenWeergave.Kolommen"/>.</summary>
    public IReadOnlyList<SeizoenCel> Cellen { get; init; } = [];

    /// <summary>The cell of a column.</summary>
    /// <param name="kolom">The column's index.</param>
    /// <returns>The cell, or an empty one outside the columns.</returns>
    public SeizoenCel Cel(int kolom) => kolom >= 0 && kolom < Cellen.Count ? Cellen[kolom] : new SeizoenCel();
}

/// <summary>One evening of one player.</summary>
public sealed record SeizoenCel
{
    /// <summary>How the player took part; <see cref="Status.None"/> for an evening they weren't on.</summary>
    public Status Status { get; init; }

    /// <summary>The points (the absence score when absent).</summary>
    public int Punten { get; init; }

    /// <summary>The pits.</summary>
    public int Pitten { get; init; }

    /// <summary>1, 2 or 3 among the evening's top 3 on points (the cell's colour); otherwise 0.</summary>
    public int Plaats { get; init; }

    /// <summary>Whether the player wasn't on this evening.</summary>
    public bool IsLeeg => Status == Status.None;

    /// <summary>Whether this is the absence score (green, R3).</summary>
    public bool IsAfwezig => Status == Status.Afwezig;
}
