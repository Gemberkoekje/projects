namespace Kluskat.application.Queries;

/// <summary>Looks up an invite and its inviter. An unknown token is not an error: it shows as "werkt niet meer".</summary>
public sealed class UitnodigingOphalenHandler(IUitnodigingStore uitnodigingen, IGebruikerStore gebruikers)
{
    private readonly IUitnodigingStore uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The token.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The invite as the page shows it.</returns>
    public Task<Result<UitnodigingOverzicht>> HandleAsync(UitnodigingOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(query, cancellationToken);
    }

    private async Task<Result<UitnodigingOverzicht>> OphalenAsync(UitnodigingOphalen query, CancellationToken cancellationToken)
    {
        var uitnodiging = await uitnodigingen.LadenAsync(query.Token, cancellationToken);
        if (!uitnodiging.IsValid)
        {
            return new UitnodigingOverzicht { Token = query.Token };
        }

        var van = await gebruikers.LadenAsync(GebruikerId.Create((Uuid)uitnodiging.Value.Van), cancellationToken);

        return new UitnodigingOverzicht
        {
            Token = uitnodiging.Value.Id,
            Status = uitnodiging.Value.Status(Clock.UtcNow()),
            Van = uitnodiging.Value.Van,
            VanNaam = van.IsValid ? van.Value.Naam : string.Empty,
            VanDier = van.IsValid ? van.Value.Dier : Dier.None,
            VanVacht = van.IsValid ? van.Value.Vacht : Vacht.None,
            AlleenVoorBestaand = !van.IsValid || !van.Value.IsEigenaar || uitnodiging.Value.Huisgenoot,
            Huisgenoot = uitnodiging.Value.Huisgenoot,
        };
    }
}
