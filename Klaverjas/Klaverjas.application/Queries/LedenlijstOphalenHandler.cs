namespace Klaverjas.application.Queries;

/// <summary>
/// Lists the members who take part, by surname, with their details as they are now. While the list is
/// off a player gets no member at all from here, so no page can show one by mistake.
/// </summary>
public sealed class LedenlijstOphalenHandler(ISpelerStore spelers, IInstellingenStore instellingen)
{
    private readonly ISpelerStore spelers = spelers ?? throw new ArgumentNullException(nameof(spelers));
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">Who asks.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The list; without members when it is off and a player asks.</returns>
    public Task<Result<Ledenlijst>> HandleAsync(LedenlijstOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(query, cancellationToken);
    }

    private async Task<Result<Ledenlijst>> OphalenAsync(LedenlijstOphalen query, CancellationToken cancellationToken)
    {
        var instelling = await instellingen.LadenAsync(cancellationToken);
        if (!instelling.LedenlijstAan && !query.VoorBeheer)
        {
            return Result.For(new Ledenlijst { Club = instelling.Club });
        }

        var alle = await spelers.AllesAsync(cancellationToken);
        return Result.For(new Ledenlijst
        {
            Aan = instelling.LedenlijstAan,
            Club = instelling.Club,
            Tekst = instelling.LedenlijstTekst,

            // Everyone counts here: a member who stopped changed the list by going off it.
            Bijgewerkt = alle.Select(s => s.Bijgewerkt).DefaultIfEmpty(DateOnly.MinValue).Max(),
            Leden = [.. alle.Where(s => s.OpLedenlijst).OrderBy(s => s.Naam, StandBerekening.NaamVolgorde).Select(LedenlijstRegel.Van)],
        });
    }
}
