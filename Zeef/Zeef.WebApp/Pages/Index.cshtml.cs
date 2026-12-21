namespace Zeef.WebApp.Pages;

/// <summary>
/// Zoeken: one box, software or games. A search runs all indexers through sieve 2 and is kept, so
/// the page shows it by id (a refresh doesn't search again) and "Downloaden" names a result by its
/// place in it.
/// </summary>
public sealed class IndexModel(
    SearchSoftwareHandler zoeken,
    ChooseReleaseHandler kiezen,
    ISearchStore zoekopdrachten) : PageModel
{
    private readonly SearchSoftwareHandler zoeken = zoeken ?? throw new ArgumentNullException(nameof(zoeken));
    private readonly ChooseReleaseHandler kiezen = kiezen ?? throw new ArgumentNullException(nameof(kiezen));
    private readonly ISearchStore zoekopdrachten = zoekopdrachten ?? throw new ArgumentNullException(nameof(zoekopdrachten));

    /// <summary>What to search for.</summary>
    [BindProperty(SupportsGet = true, Name = "q")]
    public string Vraag { get; set; } = string.Empty;

    /// <summary>Software or games.</summary>
    [BindProperty(SupportsGet = true, Name = "c")]
    public Category Categorie { get; set; } = Category.Software;

    /// <summary>The search on screen; an empty one before the first search.</summary>
    public SoftwareSearch Zoekopdracht { get; private set; } = new();

    /// <summary>Whether there is a search to show.</summary>
    public bool HeeftZoekopdracht => Zoekopdracht.Id != Guid.Empty;

    /// <summary>What went wrong, if anything did.</summary>
    public IReadOnlyList<string> Fouten { get; private set; } = [];

    /// <summary>Now, for the ages of the results.</summary>
    public DateTime Nu { get; } = Clock.UtcNow();

    /// <summary>The results that show a badge, with their places.</summary>
    public IReadOnlyList<Resultaat> Zichtbaar { get; private set; } = [];

    /// <summary>The results under "Toon zwakke resultaten".</summary>
    public IReadOnlyList<Resultaat> Zwak { get; private set; } = [];

    /// <summary>Shows the box, or a stored search.</summary>
    /// <param name="zoekopdracht">The search to show, if any.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The page.</returns>
    public async Task<IActionResult> OnGetAsync(Guid zoekopdracht, CancellationToken cancellationToken)
    {
        if (zoekopdracht != Guid.Empty)
        {
            await LadenAsync(zoekopdracht, cancellationToken);
        }

        return Page();
    }

    /// <summary>Searches, then shows the stored search.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The search's address, or the page with the reason it failed.</returns>
    public async Task<IActionResult> OnPostZoekenAsync(CancellationToken cancellationToken)
    {
        var result = await zoeken.HandleAsync(new SearchSoftware { Query = Vraag, Category = Categorie }, cancellationToken);
        if (!result.IsValid)
        {
            Fouten = Weergave.Berichten(result);
            return Page();
        }

        return RedirectToPage(new { zoekopdracht = result.Value.Id });
    }

    /// <summary>Starts a download of one result.</summary>
    /// <param name="zoekopdracht">The search.</param>
    /// <param name="index">The result's place.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Bezig, or this page with the reason it failed.</returns>
    public async Task<IActionResult> OnPostDownloadenAsync(Guid zoekopdracht, int index, CancellationToken cancellationToken)
    {
        var result = await kiezen.HandleAsync(new ChooseRelease { SearchId = zoekopdracht, Index = index }, cancellationToken);
        if (!result.IsValid)
        {
            await LadenAsync(zoekopdracht, cancellationToken);
            Fouten = [.. Fouten, .. Weergave.Berichten(result)];
            return Page();
        }

        return RedirectToPage("/Bezig");
    }

    private async Task LadenAsync(Guid id, CancellationToken cancellationToken)
    {
        var zoekopdracht = await zoekopdrachten.LoadAsync(id, cancellationToken);
        if (!zoekopdracht.IsValid)
        {
            Fouten = Weergave.Berichten(zoekopdracht);
            return;
        }

        Zoekopdracht = zoekopdracht.Value;
        Vraag = Zoekopdracht.Query;
        Categorie = Zoekopdracht.Category;
        Zichtbaar = [.. Resultaten(b => b != Badge.Hidden)];
        Zwak = [.. Resultaten(b => b == Badge.Hidden)];
    }

    private IEnumerable<Resultaat> Resultaten(Func<Badge, bool> welke)
        => Zoekopdracht.Accepted
            .Select((release, index) => new Resultaat { Zoekopdracht = Zoekopdracht.Id, Index = index, Release = release, Nu = Nu })
            .Where(r => welke(r.Release.Badge));
}
