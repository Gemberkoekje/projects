namespace Klaverjas.application.Queries;

/// <summary>Works out what removing an evening would change, without changing anything (D21).</summary>
public sealed class AvondWeghalenOphalenHandler(IAvondStore avonden, IInstellingenStore instellingen)
{
    private readonly IAvondStore avonden = avonden ?? throw new ArgumentNullException(nameof(avonden));
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The evening.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What would change, or an error when that evening is not entered.</returns>
    public Task<Result<AvondWeghalenVraag>> HandleAsync(AvondWeghalenOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(query.Datum, cancellationToken);
    }

    private async Task<Result<AvondWeghalenVraag>> OphalenAsync(DateOnly datum, CancellationToken cancellationToken)
    {
        var geladen = await avonden.LadenAsync(datum, cancellationToken);
        if (!geladen.IsValid)
        {
            return Result.WithMessages<AvondWeghalenVraag>(geladen.Messages);
        }

        var instelling = await instellingen.LadenAsync(cancellationToken);
        var alle = (await avonden.AllesAsync(cancellationToken)).Select(a => a.Datum).ToList();
        var rest = alle.Where(d => d != datum).ToList();
        var volgende = Kalender.VolgendeAvond(instelling, rest);
        var laatste = rest.DefaultIfEmpty(DateOnly.MinValue).Max();
        var gespeeld = geladen.Value.Uitslagen.Where(u => u.Status is Status.Speelt or Status.Slaper).ToList();

        return Result.For(new AvondWeghalenVraag
        {
            Datum = datum,
            Gespeeld = gespeeld.Count,
            ZonderPunten = gespeeld.TrueForAll(u => u.Punten == 0),
            VolgendeAvond = volgende,
            VolgendeVerandert = volgende != Kalender.VolgendeAvond(instelling, alle),
            LaatsteAvond = laatste,
            LaatsteVerandert = laatste < datum,
        });
    }
}
