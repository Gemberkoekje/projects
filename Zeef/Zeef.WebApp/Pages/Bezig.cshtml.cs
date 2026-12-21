using Zeef.application.Pipeline;

namespace Zeef.WebApp.Pages;

/// <summary>
/// Bezig: every download on its way, with live progress from qBittorrent and the scanner, and what
/// ended in the last week. A rejected download offers the next result of the same search.
/// </summary>
public sealed class BezigModel(
    IDownloadOverviews overzichten,
    ITorrentClient torrents,
    ScanProgress scans,
    NextCandidateFinder volgende,
    CancelDownloadHandler annuleren,
    ChooseReleaseHandler kiezen) : PageModel
{
    /// <summary>How long finished downloads stay on the page.</summary>
    public static readonly TimeSpan Terugblik = TimeSpan.FromDays(7);

    private readonly IDownloadOverviews overzichten = overzichten ?? throw new ArgumentNullException(nameof(overzichten));
    private readonly ITorrentClient torrents = torrents ?? throw new ArgumentNullException(nameof(torrents));
    private readonly ScanProgress scans = scans ?? throw new ArgumentNullException(nameof(scans));
    private readonly NextCandidateFinder volgende = volgende ?? throw new ArgumentNullException(nameof(volgende));
    private readonly CancelDownloadHandler annuleren = annuleren ?? throw new ArgumentNullException(nameof(annuleren));
    private readonly ChooseReleaseHandler kiezen = kiezen ?? throw new ArgumentNullException(nameof(kiezen));

    /// <summary>Downloads on their way.</summary>
    public IReadOnlyList<BezigRegel> Lopend { get; private set; } = [];

    /// <summary>Downloads that are seeding or ended recently.</summary>
    public IReadOnlyList<BezigRegel> Klaar { get; private set; } = [];

    /// <summary>What went wrong with the last button, if anything did.</summary>
    public IReadOnlyList<string> Fouten { get; private set; } = [];

    /// <summary>Loads the downloads.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task.</returns>
    public Task OnGetAsync(CancellationToken cancellationToken) => LadenAsync(cancellationToken);

    /// <summary>Cancels a download: out of qBittorrent, files and all.</summary>
    /// <param name="id">The download.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page.</returns>
    public async Task<IActionResult> OnPostAnnulerenAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await annuleren.HandleAsync(new CancelDownload { DownloadId = SoftwareDownloadId.Create((Uuid)id) }, cancellationToken);
        return await NaKnopAsync(result, cancellationToken);
    }

    /// <summary>"Probeer de volgende": chooses the next result of the same search.</summary>
    /// <param name="zoekopdracht">The search.</param>
    /// <param name="index">The result's place.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page.</returns>
    public async Task<IActionResult> OnPostVolgendeAsync(Guid zoekopdracht, int index, CancellationToken cancellationToken)
    {
        var result = await kiezen.HandleAsync(new ChooseRelease { SearchId = zoekopdracht, Index = index }, cancellationToken);
        return await NaKnopAsync(result, cancellationToken);
    }

    private async Task<IActionResult> NaKnopAsync(Result result, CancellationToken cancellationToken)
    {
        if (result.IsValid)
        {
            return RedirectToPage();
        }

        Fouten = Weergave.Berichten(result);
        await LadenAsync(cancellationToken);
        return Page();
    }

    private async Task LadenAsync(CancellationToken cancellationToken)
    {
        var alles = await overzichten.RecentAsync(Clock.UtcNow() - Terugblik, cancellationToken);
        var regels = await Task.WhenAll(alles
            .Where(d => d.State != DownloadState.Quarantined && d.State != DownloadState.Purged)
            .Select(d => RegelAsync(d, alles, cancellationToken)));

        Lopend = [.. regels.Where(r => DownloadStates.Running.Contains(r.Download.State))];
        Klaar = [.. regels.Where(r => !DownloadStates.Running.Contains(r.Download.State))];
    }

    private async Task<BezigRegel> RegelAsync(DownloadOverview download, IReadOnlyList<DownloadOverview> alles, CancellationToken cancellationToken)
    {
        switch (download.State)
        {
            case DownloadState.Downloading:
                var status = await torrents.StatusAsync(download.InfoHash, cancellationToken);
                return new BezigRegel { Download = download, Voortgang = status.IsValid && status.Value.Exists ? status.Value.Progress : -1 };

            case DownloadState.Scanning:
                var (gescand, totaal) = scans.Of(SoftwareDownloadId.Create((Uuid)download.Id));
                return new BezigRegel { Download = download, Gescand = gescand, TeScannen = totaal };

            case DownloadState.Rejected:
                return new BezigRegel { Download = download, Volgende = await volgende.FindAsync(download, alles, cancellationToken) };

            default:
                return new BezigRegel { Download = download };
        }
    }
}
