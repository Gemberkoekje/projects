using Klaverjas.application.Online;

namespace Klaverjas.application.Queries;

/// <summary>Lists the season's evenings, newest first, with the evenings without play among them, and what is online.</summary>
public sealed class AvondenOphalenHandler(
    IAvondStore avonden,
    IInstellingenStore instellingen,
    IVoorbereidingStore voorbereidingen,
    ISpelerStore spelers,
    IOnlineStandStore online,
    IVerzendingStore verzendingen)
{
    private readonly IVerzendingStore verzendingen = verzendingen ?? throw new ArgumentNullException(nameof(verzendingen));
    private readonly ISpelerStore spelers = spelers ?? throw new ArgumentNullException(nameof(spelers));
    private readonly IOnlineStandStore online = online ?? throw new ArgumentNullException(nameof(online));
    private readonly IVoorbereidingStore voorbereidingen = voorbereidingen ?? throw new ArgumentNullException(nameof(voorbereidingen));
    private readonly IAvondStore avonden = avonden ?? throw new ArgumentNullException(nameof(avonden));
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The overview.</returns>
    public Task<Result<AvondenOverzicht>> HandleAsync(AvondenOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(cancellationToken);
    }

    private async Task<Result<AvondenOverzicht>> OphalenAsync(CancellationToken cancellationToken)
    {
        var instelling = await instellingen.LadenAsync(cancellationToken);
        var alle = await avonden.AllesAsync(cancellationToken);
        var volgende = Kalender.VolgendeAvond(instelling, alle.Select(a => a.Datum));

        // The season shown is the latest entered evening's; before the first one, the next evening's.
        var jaar = alle.Count == 0 ? volgende.Year : alle.Max(a => a.Datum).Year;

        var gespeeld = alle
            .Where(a => a.Datum.Year == jaar)
            .Select(a => new AvondRegel
            {
                Datum = a.Datum,
                Gespeeld = a.Uitslagen.Count(u => u.Status is Status.Speelt or Status.Slaper),
                Slapers = a.Uitslagen.Count(u => u.Status == Status.Slaper),
            });

        var vrij = instelling.GeenSpeelavonden
            .Where(g => g.Datum.Year == jaar && g.Datum < volgende)
            .Select(g => new AvondRegel { Datum = g.Datum, GeenSpeelavond = g.Reden });

        // An evening entered again after it was removed is simply an evening: putting the old one back
        // would overwrite it. The others stay listed, whatever their season: Dad can always put them back.
        var ingevuld = alle.Select(a => a.Datum).ToHashSet();
        var weggehaald = (await avonden.WeggehaaldAsync(cancellationToken))
            .Where(w => !ingevuld.Contains(w.Datum))
            .OrderByDescending(w => w.Datum)
            .Select(w => new WeggehaaldeRegel
            {
                Datum = w.Datum,
                Gespeeld = w.Uitslagen.Count(u => u.Status is Status.Speelt or Status.Slaper),
                WeggehaaldOp = w.WeggehaaldOp,
            });

        var nuOnline = await online.LadenAsync(cancellationToken);
        var gewijzigd = !nuOnline.IsLeeg && HuidigeStand.IsGewijzigd(nuOnline, HuidigeStand.Bereken(await spelers.AllesAsync(cancellationToken), alle, instelling));

        return Result.For(new AvondenOverzicht
        {
            VolgendeAvond = volgende,
            VolgendeKanIngevuld = volgende <= Kalender.Vandaag(),
            VolgendeBegintSeizoen = alle.Count > 0 && volgende.Year > jaar,
            VolgendeVoorbereid = (await voorbereidingen.LadenAsync(volgende, cancellationToken)).IsValid,
            Regels = [.. gespeeld.Concat(vrij).OrderByDescending(r => r.Datum)],
            Weggehaald = [.. weggehaald],
            NogOnline = ingevuld.Count == 0 ? DateOnly.MinValue : NogOnline(nuOnline, ingevuld),
            OnlineTot = nuOnline.Stand.LaatsteAvond,
            OnlineSinds = nuOnline.OnlineSinds,
            OnlineGewijzigd = gewijzigd,
            Gemaild = [.. (await verzendingen.AllesAsync(cancellationToken)).Where(v => !v.IsProef && v.Gelukt > 0).Select(v => v.Datum).Distinct()],
        });
    }

    /// <summary>The latest evening in the standings online that is not in the program any more.</summary>
    private static DateOnly NogOnline(OnlineStand online, HashSet<DateOnly> ingevuld)
        => online.Seizoen.Kolommen
            .Where(k => k.IsGespeeld)
            .Select(k => k.Datum)
            .Append(online.Stand.LaatsteAvond)
            .Where(d => !ingevuld.Contains(d))
            .DefaultIfEmpty(DateOnly.MinValue)
            .Max();
}
