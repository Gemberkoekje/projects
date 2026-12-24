namespace Klaverjas.WebApp.Pages.Beheer;

/// <summary>
/// "Deze avond weghalen" (D21): asks first, and says what changes. The evening is kept, so Dad can put
/// it back under "Weggehaalde avonden" on Avonden.
/// </summary>
public sealed class AvondWeghalenModel(AvondWeghalenOphalenHandler ophalen, AvondWeghalenHandler weghalen) : PageModel
{
    private readonly AvondWeghalenOphalenHandler ophalen = ophalen ?? throw new ArgumentNullException(nameof(ophalen));
    private readonly AvondWeghalenHandler weghalen = weghalen ?? throw new ArgumentNullException(nameof(weghalen));

    /// <summary>The evening.</summary>
    [BindProperty(SupportsGet = true)]
    public DateOnly Datum { get; set; }

    /// <summary>What is on the evening, and what changes without it.</summary>
    public AvondWeghalenVraag Vraag { get; private set; } = new AvondWeghalenVraag();

    /// <summary>The confirmation Avonden shows afterwards.</summary>
    [TempData]
    public string Bevestiging { get; set; } = string.Empty;

    /// <summary>Asks whether the evening should go.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The question, or Avonden when that evening is not entered.</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var vraag = await ophalen.HandleAsync(new AvondWeghalenOphalen { Datum = Datum }, cancellationToken);
        if (!vraag.IsValid)
        {
            return RedirectToPage("/Beheer/Index");
        }

        Vraag = vraag.Value;
        return Page();
    }

    /// <summary>"Ja, deze avond weghalen".</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Avonden, with the confirmation; without one when the evening was already gone.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var result = await weghalen.HandleAsync(new AvondWeghalen { Datum = Datum }, cancellationToken);
        if (result.IsValid)
        {
            Bevestiging = $"De avond van {Weergave.InZin(Datum)} is weggehaald.";
        }

        return RedirectToPage("/Beheer/Index");
    }
}
