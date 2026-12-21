using Zeef.application.Pipeline;

namespace Zeef.WebApp.Pages;

/// <summary>
/// Quarantaine: what failed the scan. A ClamAV hit can only be wiped; anything else can be released
/// by hand. The worker wipes it all after <see cref="DownloadPipeline.QuarantineRetention"/>.
/// </summary>
public sealed class QuarantaineModel(
    IDownloadOverviews overzichten,
    ReleaseFromQuarantineHandler vrijgeven,
    PurgeQuarantineHandler wissen) : PageModel
{
    private readonly IDownloadOverviews overzichten = overzichten ?? throw new ArgumentNullException(nameof(overzichten));
    private readonly ReleaseFromQuarantineHandler vrijgeven = vrijgeven ?? throw new ArgumentNullException(nameof(vrijgeven));
    private readonly PurgeQuarantineHandler wissen = wissen ?? throw new ArgumentNullException(nameof(wissen));

    /// <summary>The downloads in quarantine, newest first.</summary>
    public IReadOnlyList<DownloadOverview> Downloads { get; private set; } = [];

    /// <summary>What went wrong with the last button, if anything did.</summary>
    public IReadOnlyList<string> Fouten { get; private set; } = [];

    /// <summary>Now, for the days left.</summary>
    public DateTime Nu { get; } = Clock.UtcNow();

    /// <summary>Days until the worker wipes a download.</summary>
    /// <param name="download">The download.</param>
    /// <returns>Whole days, at least 0.</returns>
    public int DagenOver(DownloadOverview download)
    {
        ArgumentNullException.ThrowIfNull(download);

        return Math.Max(0, (int)Math.Ceiling((download.StateSince + DownloadPipeline.QuarantineRetention - Nu).TotalDays));
    }

    /// <summary>Loads the downloads.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task.</returns>
    public Task OnGetAsync(CancellationToken cancellationToken) => LadenAsync(cancellationToken);

    /// <summary>"Toch vrijgeven": the worker hardlinks it into the library at its next tick.</summary>
    /// <param name="id">The download.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page.</returns>
    public async Task<IActionResult> OnPostVrijgevenAsync(Guid id, CancellationToken cancellationToken)
        => await NaKnopAsync(await vrijgeven.HandleAsync(new ReleaseFromQuarantine { DownloadId = SoftwareDownloadId.Create((Uuid)id) }, cancellationToken), cancellationToken);

    /// <summary>"Wissen": the files go now.</summary>
    /// <param name="id">The download.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page.</returns>
    public async Task<IActionResult> OnPostWissenAsync(Guid id, CancellationToken cancellationToken)
        => await NaKnopAsync(await wissen.HandleAsync(new PurgeQuarantine { DownloadId = SoftwareDownloadId.Create((Uuid)id) }, cancellationToken), cancellationToken);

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
        var alles = await overzichten.RecentAsync(Nu, cancellationToken);
        Downloads = [.. alles.Where(d => d.State == DownloadState.Quarantined)];
    }
}
