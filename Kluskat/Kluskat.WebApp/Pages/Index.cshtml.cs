namespace Kluskat.WebApp.Pages;

/// <summary>The klus screen: one klus and its buttons, or with "Laat me kiezen" a few to pick from. Never a count.</summary>
public sealed class IndexModel(
    VolgendeKlusOphalenHandler volgende,
    ProfielOphalenHandler profiel,
    KlusGedaanMeldenHandler gedaan,
    KlusOverslaanHandler overslaan,
    KlusAlGedaanHandler alGedaan,
    KlussenVasthoudenHandler vasthouden,
    OvergeslagenVrijgevenHandler vrijgeven,
    MaatjesBalkOphalenHandler balk,
    AanmoedigingenOphalenHandler aanmoedigingen,
    AanmoedigingenGezienHandler bedankt,
    ILogger<IndexModel> logger) : PageModel
{
    /// <summary>The maatjes button: who, and whether there is something new to cheer.</summary>
    public Maatjesbalk Balk { get; private set; } = new Maatjesbalk();

    /// <summary>The cheers you have not said "Dank je" for.</summary>
    public Aanmoedigingenoverzicht Aanmoedigingen { get; private set; } = new Aanmoedigingenoverzicht();

    /// <summary>What to show.</summary>
    public Keuze Keuze { get; private set; } = new Keuze();

    /// <summary>The level badge and the cat's look.</summary>
    public Profieloverzicht Profiel { get; private set; } = new Profieloverzicht();

    /// <summary>What the cat says.</summary>
    public string Aanmoediging { get; } = Weergave.Aanmoediging();

    /// <summary>A one-off message after a failed action, carried over the redirect.</summary>
    [TempData]
    public string Melding { get; set; } = string.Empty;

    /// <summary>Shows the klus to do; an invited account that has not picked its animal yet goes to the welcome first.</summary>
    /// <param name="vooruit">Whether the user asked to get ahead.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The page, or the welcome.</returns>
    public async Task<IActionResult> OnGetAsync(bool vooruit, CancellationToken cancellationToken)
    {
        if (Aanmelding.MoetKiezen(User))
        {
            return RedirectToPage("/Welkom");
        }

        var result = await volgende.HandleAsync(new VolgendeKlusOphalen { Vooruit = vooruit }, cancellationToken);

        if (result.IsValid)
        {
            Keuze = result.Value;
        }

        // On a shared list, what is on screen is held for whoever looks (never someone else's hold).
        await vasthouden.HandleAsync(
            new KlussenVasthouden { Klussen = [.. Keuze.Opties.Where(o => string.IsNullOrEmpty(o.BezigDoor)).Select(o => o.Klus.KlusId)] },
            cancellationToken);

        var stand = await profiel.HandleAsync(new ProfielOphalen(), cancellationToken);

        if (stand.IsValid)
        {
            Profiel = stand.Value;
        }

        var maatjes = await balk.HandleAsync(new MaatjesBalkOphalen(), cancellationToken);

        if (maatjes.IsValid)
        {
            Balk = maatjes.Value;
        }

        var nieuw = await aanmoedigingen.HandleAsync(new AanmoedigingenOphalen(), cancellationToken);

        if (nieuw.IsValid)
        {
            Aanmoedigingen = nieuw.Value;
        }

        return Page();
    }

    /// <summary>"Dank je" on the cheer card.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Back here, without the card.</returns>
    public async Task<IActionResult> OnPostBedanktAsync(CancellationToken cancellationToken)
    {
        var result = await bedankt.HandleAsync(new AanmoedigingenGezien(), cancellationToken);
        return result.IsValid ? RedirectToPage() : Terug(result);
    }

    /// <summary>"Gedaan!".</summary>
    /// <param name="id">The klus.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The win screen, or back here with a message.</returns>
    public async Task<IActionResult> OnPostGedaanAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await gedaan.HandleAsync(new KlusGedaanMelden { KlusId = KlusId.Create((Uuid)id) }, cancellationToken);

        if (!result.IsValid)
        {
            return Terug(result);
        }

        // Done: nothing is on screen any more, so nothing stays held. The next look holds again.
        await vasthouden.HandleAsync(new KlussenVasthouden(), cancellationToken);
        return RedirectToPage("/Gedaan", new { id });
    }

    /// <summary>"Geen zin": any other klus.</summary>
    /// <param name="id">The klus on screen.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Back here, with the next klus.</returns>
    public Task<IActionResult> OnPostGeenZinAsync(Guid id, CancellationToken cancellationToken)
        => OverslaanAsync(id, OverslaanReden.GeenZin, cancellationToken);

    /// <summary>"Geen tijd": a smaller klus.</summary>
    /// <param name="id">The klus on screen.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Back here, with the next klus.</returns>
    public Task<IActionResult> OnPostGeenTijdAsync(Guid id, CancellationToken cancellationToken)
        => OverslaanAsync(id, OverslaanReden.GeenTijd, cancellationToken);

    /// <summary>"Was al gedaan": done without the app, so it moves on without XP.</summary>
    /// <param name="id">The klus.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Back here, with the next klus.</returns>
    public async Task<IActionResult> OnPostAlGedaanAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await alGedaan.HandleAsync(new KlusAlGedaan { KlusId = KlusId.Create((Uuid)id) }, cancellationToken);

        if (!result.IsValid)
        {
            return Terug(result);
        }

        Melding = "Genoteerd. Die komt pas weer als hij aan de beurt is.";
        return RedirectToPage();
    }

    /// <summary>"Andere klussen" with "Laat me kiezen": none of these, so all of them are skipped.</summary>
    /// <param name="ids">The klussen on screen.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Back here, with others to pick from.</returns>
    public async Task<IActionResult> OnPostAndereAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        foreach (var id in ids ?? [])
        {
            var result = await overslaan.HandleAsync(new KlusOverslaan { KlusId = KlusId.Create((Uuid)id), Reden = OverslaanReden.GeenZin }, cancellationToken);

            if (!result.IsValid)
            {
                return Terug(result);
            }
        }

        return RedirectToPage();
    }

    /// <summary>"Laat ze nu toch zien": ends the skip window.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Back here.</returns>
    public async Task<IActionResult> OnPostVrijgevenAsync(CancellationToken cancellationToken)
    {
        var result = await vrijgeven.HandleAsync(new OvergeslagenVrijgeven(), cancellationToken);
        return result.IsValid ? RedirectToPage() : Terug(result);
    }

    private async Task<IActionResult> OverslaanAsync(Guid id, OverslaanReden reden, CancellationToken cancellationToken)
    {
        var result = await overslaan.HandleAsync(new KlusOverslaan { KlusId = KlusId.Create((Uuid)id), Reden = reden }, cancellationToken);
        return result.IsValid ? RedirectToPage() : Terug(result);
    }

    private RedirectToPageResult Terug(Result result)
    {
        Melding = string.Join(" ", result.Messages.Select(m => m.Message));
        logger.LogWarning("Actie op het klusscherm afgewezen: {Reden}", Melding);
        return RedirectToPage();
    }
}
