namespace Kluskat.application.Queries;

/// <summary>Who the maatjes are, and whether one of them did a klus since the current account last opened the maatje page.</summary>
public sealed class MaatjesBalkOphalenHandler(
    HuidigHuishouden huishouden,
    IMaatschapStore maatschappen,
    IGebruikerStore gebruikers,
    IMaatjeInzage inzage)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IMaatschapStore maatschappen = maatschappen ?? throw new ArgumentNullException(nameof(maatschappen));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IMaatjeInzage inzage = inzage ?? throw new ArgumentNullException(nameof(inzage));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The button's contents; no maatjes when there are none.</returns>
    public Task<Result<Maatjesbalk>> HandleAsync(MaatjesBalkOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(cancellationToken);
    }

    private async Task<Result<Maatjesbalk>> OphalenAsync(CancellationToken cancellationToken)
    {
        var ik = (Guid)(Uuid)huishouden.Gebruiker;
        var nu = Clock.UtcNow();
        var maatjes = new List<Maatje>();
        var ietsNieuws = false;

        foreach (var maatschap in (await maatschappen.VanAsync(huishouden.Gebruiker, cancellationToken)).OrderBy(m => m.Sinds))
        {
            var id = GebruikerId.Create((Uuid)maatschap.Ander(ik));
            var maatje = await gebruikers.LadenAsync(id, cancellationToken);
            if (!maatje.IsValid)
            {
                continue;
            }

            maatjes.Add(new Maatje { Naam = maatje.Value.Naam, Dier = maatje.Value.Dier, Vacht = maatje.Value.Vacht, Sinds = maatschap.Sinds });

            var gezienTot = maatschap.GezienTot(ik);
            ietsNieuws |= (await inzage.VoltooiingenAsync(id, cancellationToken))
                .Any(v => v.Op > gezienTot && v.Op <= nu && nu - v.Op <= Maatjesbeelden.Venster);
        }

        return new Maatjesbalk { Maatjes = maatjes, IetsNieuws = ietsNieuws };
    }
}
