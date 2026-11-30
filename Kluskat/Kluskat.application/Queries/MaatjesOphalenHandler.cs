namespace Kluskat.application.Queries;

/// <summary>Gathers the maatjes card: the pairs this account is in, each maatje's name and animal, and the owner's open invite.</summary>
public sealed class MaatjesOphalenHandler(
    HuidigHuishouden huishouden,
    IGebruikerStore gebruikers,
    IUitnodigingStore uitnodigingen,
    IMaatschapStore maatschappen)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IUitnodigingStore uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly IMaatschapStore maatschappen = maatschappen ?? throw new ArgumentNullException(nameof(maatschappen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The card's contents, or a message when the account is gone.</returns>
    public Task<Result<Maatjesoverzicht>> HandleAsync(MaatjesOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(cancellationToken);
    }

    private async Task<Result<Maatjesoverzicht>> OphalenAsync(CancellationToken cancellationToken)
    {
        var gebruiker = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        if (!gebruiker.IsValid)
        {
            return Result.WithMessages<Maatjesoverzicht>(gebruiker.Messages);
        }

        var maatjes = new List<Maatje>();
        foreach (var maatschap in (await maatschappen.VanAsync(huishouden.Gebruiker, cancellationToken)).OrderBy(m => m.Sinds))
        {
            var ander = await gebruikers.LadenAsync(GebruikerId.Create((Uuid)maatschap.Ander(gebruiker.Value.Id)), cancellationToken);
            if (ander.IsValid)
            {
                maatjes.Add(new Maatje { Naam = ander.Value.Naam, Dier = ander.Value.Dier, Vacht = ander.Value.Vacht, Sinds = maatschap.Sinds });
            }
        }

        var nu = Clock.UtcNow();
        var open = gebruiker.Value.IsEigenaar
            ? (await uitnodigingen.VanAsync(huishouden.Gebruiker, cancellationToken)).FirstOrDefault(u => u.Status(nu) == UitnodigingStatus.Open)
            : null;

        return new Maatjesoverzicht
        {
            MagUitnodigen = gebruiker.Value.IsEigenaar,
            OpenUitnodiging = open ?? new Uitnodiging(),
            Maatjes = maatjes,
        };
    }
}
