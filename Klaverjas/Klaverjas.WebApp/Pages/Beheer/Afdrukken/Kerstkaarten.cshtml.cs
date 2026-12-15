namespace Klaverjas.WebApp.Pages.Beheer.Afdrukken;

/// <summary>
/// "Kerstkaarten printen" (Dad, 2026-12-15, D20): a congratulation card per member, two per A4
/// portrait. The front gives the place, the points and the place on pits; the back wishes a merry
/// Christmas and names the next card evening, which Dad can change before printing.
/// </summary>
public sealed class KerstkaartenModel(KerstkaartenOphalenHandler ophalen) : PageModel
{
    private readonly KerstkaartenOphalenHandler ophalen = ophalen ?? throw new ArgumentNullException(nameof(ophalen));

    /// <summary>The next card evening on the back; <see langword="default"/> for next year's first club evening.</summary>
    [BindProperty(SupportsGet = true)]
    public DateOnly Volgende { get; set; }

    /// <summary>The cards.</summary>
    public Kerstkaarten Kaarten { get; private set; } = new Kerstkaarten();

    /// <summary>Loads the cards.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Kaarten = (await ophalen.HandleAsync(new KerstkaartenOphalen(), cancellationToken)).Value;

        if (Volgende == default)
        {
            Volgende = Kaarten.VolgendeAvond;
        }
    }
}
