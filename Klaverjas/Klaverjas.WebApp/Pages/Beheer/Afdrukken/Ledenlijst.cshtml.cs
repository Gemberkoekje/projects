namespace Klaverjas.WebApp.Pages.Beheer.Afdrukken;

/// <summary>The member list on paper (D22). Only Dad prints it, also while the list is off for the players.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LedenlijstModel(LedenlijstOphalenHandler ophalen) : PageModel
{
    private readonly LedenlijstOphalenHandler ophalen = ophalen ?? throw new ArgumentNullException(nameof(ophalen));

    /// <summary>The list.</summary>
    public Ledenlijst Lijst { get; private set; } = new Ledenlijst();

    /// <summary>Loads the list.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Lijst = (await ophalen.HandleAsync(new LedenlijstOphalen { VoorBeheer = true }, cancellationToken)).Value;
    }
}
