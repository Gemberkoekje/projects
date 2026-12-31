namespace Klaverjas.WebApp.Pages;

/// <summary>The club's rules for the players (D23), behind their password like the rest.</summary>
public sealed class SpelregelsModel(InstellingenOphalenHandler ophalen) : PageModel
{
    private readonly InstellingenOphalenHandler ophalen = ophalen ?? throw new ArgumentNullException(nameof(ophalen));

    /// <summary>The rules as Dad typed them.</summary>
    public string Tekst { get; private set; } = string.Empty;

    /// <summary>Loads the rules.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Tekst = (await ophalen.HandleAsync(new InstellingenOphalen(), cancellationToken)).Value.Spelregels;
    }
}
