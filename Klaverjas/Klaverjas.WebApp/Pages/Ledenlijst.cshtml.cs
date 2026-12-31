namespace Klaverjas.WebApp.Pages;

/// <summary>
/// The member list for the members (D22), behind the players' password and only while Dad has it on.
/// Unlike the standings it is always current: Dad's switch must work for everyone at once. For the
/// same reason no browser may keep a copy.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LedenlijstModel(LedenlijstOphalenHandler ophalen) : PageModel
{
    private readonly LedenlijstOphalenHandler ophalen = ophalen ?? throw new ArgumentNullException(nameof(ophalen));

    /// <summary>The list; without members while it is off.</summary>
    public Ledenlijst Lijst { get; private set; } = new Ledenlijst();

    /// <summary>Loads the list.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Lijst = (await ophalen.HandleAsync(new LedenlijstOphalen(), cancellationToken)).Value;
    }
}
