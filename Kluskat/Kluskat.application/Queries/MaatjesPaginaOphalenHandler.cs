namespace Kluskat.application.Queries;

/// <summary>A card per maatje: their animal, level and this week's count, and the last week's done klussen with the current account's stickers.</summary>
public sealed class MaatjesPaginaOphalenHandler(
    HuidigHuishouden huishouden,
    IMaatschapStore maatschappen,
    Maatjesbeelden beelden,
    IAanmoedigingStore aanmoedigingen)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IMaatschapStore maatschappen = maatschappen ?? throw new ArgumentNullException(nameof(maatschappen));
    private readonly Maatjesbeelden beelden = beelden ?? throw new ArgumentNullException(nameof(beelden));
    private readonly IAanmoedigingStore aanmoedigingen = aanmoedigingen ?? throw new ArgumentNullException(nameof(aanmoedigingen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The page.</returns>
    public Task<Result<Maatjespagina>> HandleAsync(MaatjesPaginaOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(cancellationToken);
    }

    private async Task<Result<Maatjespagina>> OphalenAsync(CancellationToken cancellationToken)
    {
        var ik = (Guid)(Uuid)huishouden.Gebruiker;
        var nu = Clock.UtcNow();
        var kaarten = new List<MaatjeKaart>();

        foreach (var maatschap in (await maatschappen.VanAsync(huishouden.Gebruiker, cancellationToken)).OrderBy(m => m.Sinds))
        {
            var maatje = GebruikerId.Create((Uuid)maatschap.Ander(ik));
            var beeld = await beelden.BeeldAsync(maatje, nu, cancellationToken);
            if (!beeld.IsValid)
            {
                continue;
            }

            var mijn = (await aanmoedigingen.GegevenAsync(huishouden.Gebruiker, maatje, cancellationToken))
                .GroupBy(a => a.VoltooiingId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.Op).First().Sticker);

            kaarten.Add(new MaatjeKaart
            {
                Id = beeld.Value.Maatje.Id,
                Naam = beeld.Value.Maatje.Naam,
                Dier = beeld.Value.Maatje.Dier,
                Vacht = beeld.Value.Maatje.Vacht,
                Vorm = beeld.Value.Stand.Vorm,
                Accessoire = beeld.Value.Accessoire,
                Level = beeld.Value.Stand.Level,
                DezeWeek = beeld.Value.Stand.DezeWeek,
                Gedaan =
                [
                    .. beeld.Value.Recent.Select(v => new GedaanKlus
                    {
                        VoltooiingId = v.Id,
                        Naam = v.Naam,
                        Ruimte = v.Ruimte,
                        Op = v.Op,
                        MijnSticker = mijn.GetValueOrDefault(v.Id),
                    }),
                ],
            });
        }

        return new Maatjespagina { Maatjes = kaarten };
    }
}
