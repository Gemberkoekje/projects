namespace Kluskat.WebApp.Pages;

/// <summary>
/// The maatje page: what each maatje did on the klus screen in the last week, with a sticker to give.
/// Never what is left, never a skip. Opening it clears the dot on the klus screen.
/// </summary>
public sealed class MaatjesModel(
    MaatjesPaginaOphalenHandler ophalen,
    MaatjesGezienHandler gezien,
    AanmoedigenHandler aanmoedigen,
    ILogger<MaatjesModel> logger) : PageModel
{
    /// <summary>The cards.</summary>
    public Maatjespagina Pagina { get; private set; } = new Maatjespagina();

    /// <summary>The current moment, for the day headings.</summary>
    public DateTime Nu { get; } = Clock.UtcNow();

    /// <summary>A one-off message after a failed cheer, carried over the redirect.</summary>
    [TempData]
    public string Melding { get; set; } = string.Empty;

    /// <summary>Shows the page and remembers that you looked.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var result = await ophalen.HandleAsync(new MaatjesPaginaOphalen(), cancellationToken);

        if (result.IsValid)
        {
            Pagina = result.Value;
        }

        await gezien.HandleAsync(new MaatjesGezien(), cancellationToken);
    }

    /// <summary>A tap on a sticker.</summary>
    /// <param name="maatje">The maatje's account.</param>
    /// <param name="voltooiing">Their completion.</param>
    /// <param name="sticker">The sticker.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Back to the same klus on this page.</returns>
    public async Task<IActionResult> OnPostJuichenAsync(Guid maatje, Guid voltooiing, Sticker sticker, CancellationToken cancellationToken)
    {
        var result = await aanmoedigen.HandleAsync(new Aanmoedigen { Maatje = maatje, Voltooiing = voltooiing, Sticker = sticker }, cancellationToken);

        if (!result.IsValid)
        {
            Melding = string.Join(" ", result.Messages.Select(m => m.Message));
            logger.LogWarning("Aanmoedigen afgewezen: {Reden}", Melding);
        }

        return RedirectToPage(pageName: null, pageHandler: null, routeValues: null, fragment: $"v-{voltooiing:N}");
    }
}
