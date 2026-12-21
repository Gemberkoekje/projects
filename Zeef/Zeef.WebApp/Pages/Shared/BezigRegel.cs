namespace Zeef.WebApp.Pages.Shared;

/// <summary>One download on the Bezig page, with what was looked up live for it.</summary>
public sealed record BezigRegel
{
    /// <summary>The download.</summary>
    public required DownloadOverview Download { get; init; }

    /// <summary>qBittorrent's progress (0 to 1) while downloading; negative when unknown.</summary>
    public double Voortgang { get; init; } = -1;

    /// <summary>Files scanned so far, while scanning.</summary>
    public int Gescand { get; init; }

    /// <summary>Files to scan, while scanning; 0 when no scan is running.</summary>
    public int TeScannen { get; init; }

    /// <summary>The next result of the same search, after a rejection; check <c>IsValid</c>.</summary>
    public Result<Candidate> Volgende { get; init; } = Result.WithMessages<Candidate>(ValidationMessage.Error("Geen volgende."));
}
