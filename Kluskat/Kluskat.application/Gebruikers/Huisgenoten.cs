namespace Kluskat.application.Gebruikers;

/// <summary>
/// Sharing a list (DESIGN.md §10): joining through a housemate link, and stopping. Two per household
/// for now. Joining points the account at the inviter's list and parks its own (nothing moves);
/// stopping points it back. Either way the two stay maatjes.
/// </summary>
public sealed class Huisgenoten(
    HuidigHuishouden huishouden,
    IGebruikerStore gebruikers,
    IUitnodigingStore uitnodigingen,
    IMaatschapStore maatschappen,
    ISessieStore sessies,
    IVasthoudingStore vasthoudingen,
    ILogger<Huisgenoten> logger)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IUitnodigingStore uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly IMaatschapStore maatschappen = maatschappen ?? throw new ArgumentNullException(nameof(maatschappen));
    private readonly ISessieStore sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));
    private readonly IVasthoudingStore vasthoudingen = vasthoudingen ?? throw new ArgumentNullException(nameof(vasthoudingen));
    private readonly ILogger<Huisgenoten> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>The signed-in account takes a housemate link: from now on it uses the inviter's list.</summary>
    /// <param name="uitnodiging">The housemate link.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or why it cannot share this list.</returns>
    public Task<Result> DelenAsync(Uitnodiging uitnodiging, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uitnodiging);

        return GaanDelenAsync(uitnodiging, cancellationToken);
    }

    private async Task<Result> GaanDelenAsync(Uitnodiging uitnodiging, CancellationToken cancellationToken)
    {
        var nu = Clock.UtcNow();
        var gebruiker = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        var van = await gebruikers.LadenAsync(GebruikerId.Create((Uuid)uitnodiging.Van), cancellationToken);

        if (!uitnodiging.Huisgenoot || uitnodiging.Status(nu) != UitnodigingStatus.Open || !gebruiker.IsValid || !van.IsValid)
        {
            return Fout(Uitnodigingen.WerktNietMeer);
        }

        if (van.Value.Id == gebruiker.Value.Id)
        {
            return Fout("Dit is je eigen uitnodiging. Stuur hem aan wie bij je woont.");
        }

        var bezwaar = await BezwaarAsync(gebruiker.Value, van.Value, cancellationToken);
        if (!string.IsNullOrEmpty(bezwaar))
        {
            return Fout(bezwaar);
        }

        await gebruikers.OpslaanAsync(gebruiker.Value with { Huishouden = van.Value.Id, HuishoudenSinds = nu }, cancellationToken);
        await uitnodigingen.OpslaanAsync(uitnodiging with { GebruiktDoor = gebruiker.Value.Id, GebruiktOp = nu }, cancellationToken);

        var bestaand = await maatschappen.VanAsync(gebruiker.Value.GebruikerId, cancellationToken);
        if (!bestaand.Any(m => m.Met(van.Value.Id)))
        {
            await maatschappen.OpslaanAsync(new Maatschap { Id = Guid.NewGuid(), A = van.Value.Id, B = gebruiker.Value.Id, Sinds = nu }, cancellationToken);
        }

        // The skips were about the parked list.
        await sessies.OpslaanAsync(new Sessie(), cancellationToken);

        logger.LogInformation("{GebruikerId} deelt nu de lijst van {Lijst}; de eigen lijst is geparkeerd.", gebruiker.Value.Id, van.Value.Id);
        return Result.OK;
    }

    /// <summary>
    /// Stops sharing with a housemate, from either side: the one who shares the other's list goes back
    /// to its own. Its holds on the shared list go.
    /// </summary>
    /// <param name="huisgenoot">The housemate.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message when the two do not share a list.</returns>
    public async Task<Result> StoppenAsync(GebruikerId huisgenoot, CancellationToken cancellationToken = default)
    {
        var ik = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        var ander = await gebruikers.LadenAsync(huisgenoot, cancellationToken);
        if (!ik.IsValid || !ander.IsValid)
        {
            return Fout("Jullie delen geen lijst.");
        }

        Gebruiker deelnemer;
        if (ik.Value.Huishouden == ander.Value.Id)
        {
            deelnemer = ik.Value;
        }
        else if (ander.Value.Huishouden == ik.Value.Id)
        {
            deelnemer = ander.Value;
        }
        else
        {
            return Fout("Jullie delen geen lijst.");
        }

        // Either way the current list is the shared one, so the holds can go from here.
        await vasthoudingen.VervangenAsync(deelnemer.GebruikerId, [], cancellationToken);
        await gebruikers.OpslaanAsync(deelnemer with { Huishouden = Guid.Empty, HuishoudenSinds = DateTime.MinValue }, cancellationToken);

        if (deelnemer.Id == ik.Value.Id)
        {
            await sessies.OpslaanAsync(new Sessie(), cancellationToken);
        }

        logger.LogInformation("{GebruikerId} deelt de lijst van {Lijst} niet meer; de eigen lijst is terug.", deelnemer.Id, deelnemer.Huishouden);
        return Result.OK;
    }

    private async Task<string> BezwaarAsync(Gebruiker gebruiker, Gebruiker van, CancellationToken cancellationToken)
    {
        if (gebruiker.Huishouden == van.Id)
        {
            return "Jullie delen deze lijst al.";
        }

        if (van.DeeltLijstVanAnder || (await gebruikers.OpLijstAsync(van.GebruikerId, cancellationToken)).Count > 0)
        {
            return $"{van.Naam} deelt al een lijst met iemand anders. Met twee is het huis vol.";
        }

        if (gebruiker.DeeltLijstVanAnder)
        {
            var lijst = await gebruikers.LadenAsync(gebruiker.Lijst, cancellationToken);
            return $"Je deelt al de lijst van {(lijst.IsValid ? lijst.Value.Naam : "iemand anders")}. Stop daar eerst mee op je profiel.";
        }

        var mijn = await gebruikers.OpLijstAsync(gebruiker.GebruikerId, cancellationToken);
        return mijn.Count > 0
            ? $"Je deelt je lijst al met {mijn[0].Naam}. Stop daar eerst mee op je profiel."
            : string.Empty;
    }

    private static Result Fout(string melding) => Result.WithMessages(ValidationMessage.Error(melding));
}
