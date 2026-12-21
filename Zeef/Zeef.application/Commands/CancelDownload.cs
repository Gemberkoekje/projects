namespace Zeef.application.Commands;

/// <summary>"Annuleren": stop a download and delete what it fetched.</summary>
public sealed record CancelDownload
{
    /// <summary>The download.</summary>
    public SoftwareDownloadId DownloadId { get; init; }
}
