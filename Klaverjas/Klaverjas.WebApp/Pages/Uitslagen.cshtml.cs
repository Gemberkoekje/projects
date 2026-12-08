namespace Klaverjas.WebApp.Pages;

/// <summary>
/// "Alle uitslagen" (Dad, 2026-12-08): every evening of the season as it went online, so the players
/// can see for themselves that old scores stay as they were. A computer shows everyone in one grid; a
/// phone shows the evenings of one player picked by name. Read-only, behind the players' password
/// like the standings, and frozen with them: a correction shows once Dad puts the stand online (D2).
/// </summary>
public sealed class UitslagenModel(OnlineStandOphalenHandler ophalen) : PageModel
{
    private readonly OnlineStandOphalenHandler ophalen = ophalen ?? throw new ArgumentNullException(nameof(ophalen));

    /// <summary>The player picked on a phone; <see cref="Guid.Empty"/> for none yet.</summary>
    [BindProperty(SupportsGet = true)]
    public Guid Speler { get; set; }

    /// <summary>What is online.</summary>
    public OnlineStand Online { get; private set; } = new OnlineStand();

    /// <summary>The picked player's row; an empty row when nobody is picked.</summary>
    public SeizoenRegel Gekozen { get; private set; } = new SeizoenRegel();

    /// <summary>Whether a player is picked and on the page.</summary>
    public bool HeeftGekozen => Gekozen.SpelerId != Guid.Empty;

    /// <summary>Loads what is online.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Online = (await ophalen.HandleAsync(new OnlineStandOphalen(), cancellationToken)).Value;
        Gekozen = Online.Seizoen.Leden.Concat(Online.Seizoen.Invallers).FirstOrDefault(r => r.SpelerId == Speler) ?? new SeizoenRegel();
    }
}
