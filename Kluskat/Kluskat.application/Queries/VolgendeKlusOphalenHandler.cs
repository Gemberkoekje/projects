namespace Kluskat.application.Queries;

/// <summary>
/// Picks the klus to show, or the klussen to choose from when the profile says "Laat me kiezen".
/// Looking is not a tap: it never extends the skip window.
/// </summary>
public sealed class VolgendeKlusOphalenHandler(
    HuidigHuishouden huishouden,
    IKlusOverzichtStore overzichten,
    ISessieStore sessies,
    IProfielStore profielen,
    IVasthoudingStore vasthoudingen,
    IGebruikerStore gebruikers)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IVasthoudingStore vasthoudingen = vasthoudingen ?? throw new ArgumentNullException(nameof(vasthoudingen));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IKlusOverzichtStore overzichten = overzichten ?? throw new ArgumentNullException(nameof(overzichten));
    private readonly ISessieStore sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));
    private readonly IProfielStore profielen = profielen ?? throw new ArgumentNullException(nameof(profielen));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What to show.</returns>
    public Task<Result<Keuze>> HandleAsync(VolgendeKlusOphalen query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return OphalenAsync(query, cancellationToken);
    }

    private async Task<Result<Keuze>> OphalenAsync(VolgendeKlusOphalen query, CancellationToken cancellationToken)
    {
        var nu = Clock.UtcNow();
        var klussen = await overzichten.ActieveAsync(cancellationToken);
        var sessie = (await sessies.LadenAsync(cancellationToken)).Actueel(nu);
        var aantal = (await profielen.LadenAsync(cancellationToken)).ZelfKiezen ? KlusKiezer.AantalOpties : 1;
        var bezig = await BezigAsync(nu, cancellationToken);

        return Result.For(KlusKiezer.Kies(klussen, sessie, nu, query.Vooruit, aantal, bezig));
    }

    /// <summary>The klussen held for a housemate right now, with the housemate's name.</summary>
    private async Task<Dictionary<Guid, string>> BezigAsync(DateTime nu, CancellationToken cancellationToken)
    {
        var ik = (Guid)(Uuid)huishouden.Gebruiker;
        var anderen = (await vasthoudingen.AlleAsync(cancellationToken)).Where(v => v.Door != ik && v.IsGeldig(nu)).ToList();
        var namen = new Dictionary<Guid, string>();

        foreach (var door in anderen.Select(v => v.Door).Distinct())
        {
            var gebruiker = await gebruikers.LadenAsync(GebruikerId.Create((Uuid)door), cancellationToken);
            namen[door] = gebruiker.IsValid ? gebruiker.Value.Naam : "Je huisgenoot";
        }

        return anderen.ToDictionary(v => v.Id, v => namen[v.Door]);
    }
}
