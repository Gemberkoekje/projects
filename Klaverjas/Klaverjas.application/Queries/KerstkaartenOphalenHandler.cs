namespace Klaverjas.application.Queries;

/// <summary>
/// A Christmas card per member in the standings of the latest entered evening's season, in order of
/// place, with the place and total on points and on pits (D20). Substitutes are never ranked (R4), so
/// they get none. The standings are the ones entered, as on Dad's own Stand page, whether or not they
/// are online yet. The next card evening is next year's first club evening.
/// </summary>
public sealed class KerstkaartenOphalenHandler(IAvondStore avonden, ISpelerStore spelers, IInstellingenStore instellingen)
{
    private readonly IAvondStore avonden = avonden ?? throw new ArgumentNullException(nameof(avonden));
    private readonly ISpelerStore spelers = spelers ?? throw new ArgumentNullException(nameof(spelers));
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The cards.</returns>
    public Task<Result<Kerstkaarten>> HandleAsync(KerstkaartenOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(cancellationToken);
    }

    private async Task<Result<Kerstkaarten>> OphalenAsync(CancellationToken cancellationToken)
    {
        var instelling = await instellingen.LadenAsync(cancellationToken);
        var alle = await avonden.AllesAsync(cancellationToken);
        var jaar = alle.Count == 0 ? Kalender.Vandaag().Year : alle.Max(a => a.Datum).Year;
        var stand = StandBerekening.Bereken(await spelers.AllesAsync(cancellationToken), alle, instelling, jaar);

        return Result.For(new Kerstkaarten
        {
            Jaar = jaar,
            Club = instelling.Club,
            LaatsteAvond = stand.LaatsteAvond,
            VolgendeAvond = Kalender.EersteSpeelavond(jaar + 1, instelling),
            Lijst = [.. stand.Punten.Select(Kaart)],
        });
    }

    private static Kerstkaart Kaart(StandRegel regel) => new Kerstkaart
    {
        Naam = regel.Speler.Naam,
        Plaats = regel.Plaats,
        Punten = regel.Totaal,
        PlaatsPitten = regel.PlaatsPitten,
        Pitten = regel.Pitten,
    };
}
