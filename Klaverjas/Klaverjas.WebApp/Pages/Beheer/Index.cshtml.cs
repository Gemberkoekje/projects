namespace Klaverjas.WebApp.Pages.Beheer;

/// <summary>
/// Avonden: the next evening with "Uitslag invullen", then the season so far, and the evenings Dad
/// took out, with "Terugzetten" (D21).
/// </summary>
public sealed class IndexModel(AvondenOphalenHandler avondenOphalen, AvondTerugzettenHandler terugzetten) : PageModel
{
    private readonly AvondenOphalenHandler avondenOphalen = avondenOphalen ?? throw new ArgumentNullException(nameof(avondenOphalen));
    private readonly AvondTerugzettenHandler terugzetten = terugzetten ?? throw new ArgumentNullException(nameof(terugzetten));

    /// <summary>The overview.</summary>
    public AvondenOverzicht Overzicht { get; private set; } = new AvondenOverzicht();

    /// <summary>The confirmation after an Excel import.</summary>
    [TempData]
    public string Ingelezen { get; set; } = string.Empty;

    /// <summary>The confirmation after an evening was taken out or put back.</summary>
    [TempData]
    public string Bevestiging { get; set; } = string.Empty;

    /// <summary>Why putting an evening back was refused.</summary>
    public string Fout { get; private set; } = string.Empty;

    /// <summary>Another evening to open, typed in the date field.</summary>
    [BindProperty(SupportsGet = true)]
    public DateOnly Andere { get; set; }

    /// <summary>Loads the overview.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Overzicht = (await avondenOphalen.HandleAsync(new AvondenOphalen(), cancellationToken)).Value;
    }

    /// <summary>"Terugzetten" next to a removed evening.</summary>
    /// <param name="datum">The evening.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>This page with the confirmation, or with why not.</returns>
    public async Task<IActionResult> OnPostTerugzettenAsync(DateOnly datum, CancellationToken cancellationToken)
    {
        var result = await terugzetten.HandleAsync(new AvondTerugzetten { Datum = datum }, cancellationToken);

        if (result.IsValid)
        {
            Bevestiging = $"De avond van {Weergave.InZin(datum)} is teruggezet.";
            return RedirectToPage();
        }

        Fout = string.Join(" ", result.Messages.Select(m => m.Message ?? string.Empty));
        await OnGetAsync(cancellationToken);
        return Page();
    }

    /// <summary>Opens the entry screen of the date typed under the list.</summary>
    /// <returns>The entry screen, or this page when no date was given.</returns>
    public IActionResult OnGetOpenen()
        => Andere == default ? RedirectToPage() : RedirectToPage("/Beheer/Uitslag", new { datum = Weergave.Iso(Andere) });
}
