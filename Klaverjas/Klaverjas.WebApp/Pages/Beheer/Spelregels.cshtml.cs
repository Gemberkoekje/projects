namespace Klaverjas.WebApp.Pages.Beheer;

/// <summary>"Spelregels wijzigen" (D23): the rules as plain text in one box, with a preview and the way back.</summary>
public sealed class SpelregelsModel(
    InstellingenOphalenHandler ophalen,
    SpelregelsOpslaanHandler opslaan,
    SpelregelsTerughalenHandler terughalen) : PageModel
{
    private readonly InstellingenOphalenHandler ophalen = ophalen ?? throw new ArgumentNullException(nameof(ophalen));
    private readonly SpelregelsOpslaanHandler opslaan = opslaan ?? throw new ArgumentNullException(nameof(opslaan));
    private readonly SpelregelsTerughalenHandler terughalen = terughalen ?? throw new ArgumentNullException(nameof(terughalen));

    /// <summary>The text in the box.</summary>
    [BindProperty]
    public string Tekst { get; set; } = string.Empty;

    /// <summary>The confirmation of the last change.</summary>
    [TempData]
    public string Bevestiging { get; set; } = string.Empty;

    /// <summary>Why the last change was refused.</summary>
    public IReadOnlyList<string> Meldingen { get; private set; } = [];

    /// <summary>Whether there is a text to bring back.</summary>
    public bool HeeftVorige { get; private set; }

    /// <summary>Whether this shows the typed text as the players would see it.</summary>
    public bool IsVoorbeeld { get; private set; }

    /// <summary>Shows the rules to change.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LadenAsync(cancellationToken);
    }

    /// <summary>"Opslaan".</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The page with a confirmation, or with what is wrong.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var result = await opslaan.HandleAsync(new SpelregelsOpslaan { Tekst = Tekst }, cancellationToken);
        return await AfrondenAsync(result, "Opgeslagen. De spelers zien vanaf nu deze spelregels.", cancellationToken);
    }

    /// <summary>"Zo zien de spelers het": the typed text on the players' page, without saving it.</summary>
    /// <returns>The preview.</returns>
    public IActionResult OnPostVoorbeeld()
    {
        IsVoorbeeld = true;
        return Page();
    }

    /// <summary>"Vorige tekst terughalen".</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The page with a confirmation, or with what is wrong.</returns>
    public async Task<IActionResult> OnPostTerughalenAsync(CancellationToken cancellationToken)
    {
        var result = await terughalen.HandleAsync(new SpelregelsTerughalen(), cancellationToken);
        return await AfrondenAsync(result, "De vorige tekst staat er weer, ook voor de spelers. Toch liever de andere? Klik nog een keer op Vorige tekst terughalen.", cancellationToken);
    }

    private async Task<IActionResult> AfrondenAsync(Result result, string bevestiging, CancellationToken cancellationToken)
    {
        if (result.IsValid)
        {
            Bevestiging = bevestiging;
            return RedirectToPage("/Beheer/Spelregels", null, null);
        }

        Meldingen = [.. result.Messages.Select(m => m.Message ?? string.Empty)];
        await LadenAsync(cancellationToken);
        return Page();
    }

    private async Task LadenAsync(CancellationToken cancellationToken)
    {
        var instellingen = (await ophalen.HandleAsync(new InstellingenOphalen(), cancellationToken)).Value;
        Tekst = instellingen.Spelregels;
        HeeftVorige = instellingen.VorigeSpelregels.Length > 0;
    }
}
