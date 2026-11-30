namespace Kluskat.application.Queries;

/// <summary>
/// The new cheers for the current account, each with the cheerer's animal as it looks now. A cheer on a
/// completion that was taken back since is left out: it went with the klus.
/// </summary>
public sealed class AanmoedigingenOphalenHandler(
    HuidigHuishouden huishouden,
    IAanmoedigingStore aanmoedigingen,
    IVoltooiingStore voltooiingen,
    Maatjesbeelden beelden)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IAanmoedigingStore aanmoedigingen = aanmoedigingen ?? throw new ArgumentNullException(nameof(aanmoedigingen));
    private readonly IVoltooiingStore voltooiingen = voltooiingen ?? throw new ArgumentNullException(nameof(voltooiingen));
    private readonly Maatjesbeelden beelden = beelden ?? throw new ArgumentNullException(nameof(beelden));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The new cheers, newest first; none when there are none.</returns>
    public Task<Result<Aanmoedigingenoverzicht>> HandleAsync(AanmoedigingenOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(cancellationToken);
    }

    private async Task<Result<Aanmoedigingenoverzicht>> OphalenAsync(CancellationToken cancellationToken)
    {
        var nieuw = await aanmoedigingen.NieuwVoorAsync(huishouden.Gebruiker, cancellationToken);
        if (nieuw.Count == 0)
        {
            return new Aanmoedigingenoverzicht();
        }

        var nogGedaan = (await voltooiingen.AlleAsync(cancellationToken)).Select(v => v.Id).ToHashSet();
        var nu = Clock.UtcNow();
        var juichers = new Dictionary<Guid, MaatjeBeeld>();
        var lijst = new List<OntvangenAanmoediging>();

        foreach (var aanmoediging in nieuw.Where(a => nogGedaan.Contains(a.VoltooiingId)).OrderByDescending(a => a.Op))
        {
            if (!juichers.TryGetValue(aanmoediging.Van, out var juicher))
            {
                var beeld = await beelden.BeeldAsync(GebruikerId.Create((Uuid)aanmoediging.Van), nu, cancellationToken);
                if (!beeld.IsValid)
                {
                    continue;
                }

                juicher = beeld.Value;
                juichers[aanmoediging.Van] = juicher;
            }

            lijst.Add(new OntvangenAanmoediging
            {
                VanNaam = juicher.Maatje.Naam,
                VanDier = juicher.Maatje.Dier,
                VanVacht = juicher.Maatje.Vacht,
                VanVorm = juicher.Stand.Vorm,
                VanAccessoire = juicher.Accessoire,
                KlusNaam = aanmoediging.KlusNaam,
                Sticker = aanmoediging.Sticker,
            });
        }

        return new Aanmoedigingenoverzicht { Nieuw = lijst };
    }
}
