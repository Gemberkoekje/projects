namespace Zeef.WebApp.Pages;

/// <summary>
/// Regels: how strict the sieve is. Indexers come from Prowlarr; a new one counts as open until it is
/// rated here. The form is one form: a chip's × and Enter in an add field save it as a whole, like
/// "Opslaan" does, so nothing typed elsewhere on the page is lost.
/// </summary>
public sealed class RegelsModel(
    IRuleSetStore regels,
    IIndexerSearch indexers,
    SaveRulesHandler opslaan) : PageModel
{
    private readonly IRuleSetStore regels = regels ?? throw new ArgumentNullException(nameof(regels));
    private readonly IIndexerSearch indexers = indexers ?? throw new ArgumentNullException(nameof(indexers));
    private readonly SaveRulesHandler opslaan = opslaan ?? throw new ArgumentNullException(nameof(opslaan));

    /// <summary>The tier per Prowlarr indexer id.</summary>
    [BindProperty]
    public Dictionary<int, IndexerTier> Tiers { get; set; } = [];

    /// <summary>Words that reject a release.</summary>
    [BindProperty]
    public List<string> Woorden { get; set; } = [];

    /// <summary>Uploaders and groups that earn points.</summary>
    [BindProperty]
    public List<string> Goed { get; set; } = [];

    /// <summary>Uploaders and groups that reject a release.</summary>
    [BindProperty]
    public List<string> Geblokkeerd { get; set; } = [];

    /// <summary>A word to add.</summary>
    [BindProperty]
    public string NieuwWoord { get; set; } = string.Empty;

    /// <summary>A good uploader or group to add.</summary>
    [BindProperty]
    public string NieuwGoed { get; set; } = string.Empty;

    /// <summary>A blocked uploader or group to add.</summary>
    [BindProperty]
    public string NieuwGeblokkeerd { get; set; } = string.Empty;

    /// <summary>Fewer seeders rejects.</summary>
    [BindProperty]
    public int MinimumSeeders { get; set; }

    /// <summary>Green from this score.</summary>
    [BindProperty]
    public int GroenVanaf { get; set; }

    /// <summary>Orange from this score.</summary>
    [BindProperty]
    public int OranjeVanaf { get; set; }

    /// <summary>Prowlarr's torrent indexers, when it answered.</summary>
    public IReadOnlyList<Indexer> Indexers { get; private set; } = [];

    /// <summary>Why Prowlarr's indexers are missing, if they are.</summary>
    public string IndexerFout { get; private set; } = string.Empty;

    /// <summary>What is wrong with the posted rules, if anything is.</summary>
    public IReadOnlyList<string> Fouten { get; private set; } = [];

    /// <summary>Set after a save, shown once; TempData leaves it null on every other request.</summary>
    [TempData]
    public string Opgeslagen { get; set; } = string.Empty;

    /// <summary>The tier an indexer shows with: its own, or open.</summary>
    /// <param name="indexerId">Prowlarr's id.</param>
    /// <returns>The tier.</returns>
    public IndexerTier TierVan(int indexerId) => Tiers.TryGetValue(indexerId, out var tier) && tier != IndexerTier.None ? tier : IndexerTier.Open;

    /// <summary>Shows the rules.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var huidig = await regels.LoadAsync(cancellationToken);
        Tiers = huidig.Tiers.ToDictionary(t => t.Key, t => t.Value);
        Woorden = [.. huidig.BlockedWords];
        Goed = [.. huidig.Allowlist];
        Geblokkeerd = [.. huidig.Blocklist];
        MinimumSeeders = huidig.MinimumSeeders;
        GroenVanaf = huidig.GreenFrom;
        OranjeVanaf = huidig.OrangeFrom;
        await IndexersLadenAsync(cancellationToken);
    }

    /// <summary>Saves the rules, with one chip removed when a × was pressed.</summary>
    /// <param name="wegWoord">A blocked word to remove.</param>
    /// <param name="wegGoed">A good uploader to remove.</param>
    /// <param name="wegGeblokkeerd">A blocked uploader to remove.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The page again.</returns>
    public async Task<IActionResult> OnPostAsync(string wegWoord, string wegGoed, string wegGeblokkeerd, CancellationToken cancellationToken)
    {
        var bewaard = await regels.LoadAsync(cancellationToken);

        // Indexers that weren't on the page (Prowlarr didn't answer, or dropped one) keep their tier.
        var tiers = bewaard.Tiers.ToDictionary(t => t.Key, t => t.Value);
        foreach (var (id, tier) in Tiers)
        {
            tiers[id] = tier;
        }

        var result = await opslaan.HandleAsync(
            new SaveRules
            {
                Tiers = tiers,
                BlockedWords = Bijwerken(Woorden, NieuwWoord, wegWoord),
                Allowlist = Bijwerken(Goed, NieuwGoed, wegGoed),
                Blocklist = Bijwerken(Geblokkeerd, NieuwGeblokkeerd, wegGeblokkeerd),
                MinimumSeeders = MinimumSeeders,
                GreenFrom = GroenVanaf,
                OrangeFrom = OranjeVanaf,
            },
            cancellationToken);

        if (!result.IsValid)
        {
            Fouten = Weergave.Berichten(result);
            await IndexersLadenAsync(cancellationToken);
            return Page();
        }

        Opgeslagen = "Opgeslagen. De volgende zoekopdracht gebruikt deze regels.";
        return RedirectToPage();
    }

    private static List<string> Bijwerken(IEnumerable<string> lijst, string nieuw, string weg)
    {
        var bijgewerkt = (lijst ?? []).Where(w => !string.Equals(w, weg, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(nieuw))
        {
            bijgewerkt.Add(nieuw.Trim());
        }

        return bijgewerkt;
    }

    private async Task IndexersLadenAsync(CancellationToken cancellationToken)
    {
        var gevonden = await indexers.IndexersAsync(cancellationToken);
        if (gevonden.IsValid)
        {
            Indexers = [.. gevonden.Value.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)];
        }
        else
        {
            IndexerFout = string.Join(" ", Weergave.Berichten(gevonden));
        }
    }
}
