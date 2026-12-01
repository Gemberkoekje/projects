namespace Kluskat.application.Queries;

/// <summary>Gathers the "Huisgenoten" card: who shares the list with this account, and its open housemate link.</summary>
public sealed class HuisgenotenOphalenHandler(HuidigHuishouden huishouden, IGebruikerStore gebruikers, IUitnodigingStore uitnodigingen)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IUitnodigingStore uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The card's contents, or a message when the account is gone.</returns>
    public Task<Result<Huisgenotenkaart>> HandleAsync(HuisgenotenOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(cancellationToken);
    }

    private async Task<Result<Huisgenotenkaart>> OphalenAsync(CancellationToken cancellationToken)
    {
        var ik = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        if (!ik.IsValid)
        {
            return Result.WithMessages<Huisgenotenkaart>(ik.Messages);
        }

        var huisgenoten = new List<Huisgenootoverzicht>();
        if (ik.Value.DeeltLijstVanAnder)
        {
            var lijst = await gebruikers.LadenAsync(ik.Value.Lijst, cancellationToken);
            if (lijst.IsValid)
            {
                huisgenoten.Add(Overzicht(lijst.Value, ik.Value.HuishoudenSinds));
            }
        }
        else
        {
            huisgenoten.AddRange((await gebruikers.OpLijstAsync(ik.Value.GebruikerId, cancellationToken)).Select(g => Overzicht(g, g.HuishoudenSinds)));
        }

        var nu = Clock.UtcNow();
        var open = (await uitnodigingen.VanAsync(huishouden.Gebruiker, cancellationToken)).FirstOrDefault(u => u.Huisgenoot && u.Status(nu) == UitnodigingStatus.Open);

        return new Huisgenotenkaart
        {
            Huisgenoten = huisgenoten,
            DeeltLijstVanAnder = ik.Value.DeeltLijstVanAnder,
            OpenUitnodiging = open ?? new Uitnodiging(),
        };
    }

    private static Huisgenootoverzicht Overzicht(Gebruiker gebruiker, DateTime sinds)
        => new Huisgenootoverzicht { Id = gebruiker.Id, Naam = gebruiker.Naam, Dier = gebruiker.Dier, Vacht = gebruiker.Vacht, Sinds = sinds };
}
