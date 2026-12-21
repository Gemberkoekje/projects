namespace Zeef.application.ReadModels;

/// <summary>How the pages group the states of a download.</summary>
public static class DownloadStates
{
    /// <summary>On its way: from "Downloaden" up to and including the scan.</summary>
    public static readonly IReadOnlySet<DownloadState> Running = new HashSet<DownloadState>
    {
        DownloadState.Chosen,
        DownloadState.FetchingMetadata,
        DownloadState.Inspected,
        DownloadState.Downloading,
        DownloadState.Scanning,
    };

    /// <summary>Finished, one way or another; shown for a while under "Klaar en afgekeurd".</summary>
    public static readonly IReadOnlySet<DownloadState> Ended = new HashSet<DownloadState>
    {
        DownloadState.Done,
        DownloadState.Rejected,
        DownloadState.Cancelled,
        DownloadState.Purged,
    };
}
