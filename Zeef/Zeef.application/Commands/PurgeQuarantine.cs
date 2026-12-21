namespace Zeef.application.Commands;

/// <summary>"Wissen": delete a quarantined release for good.</summary>
public sealed record PurgeQuarantine
{
    /// <summary>The download.</summary>
    public SoftwareDownloadId DownloadId { get; init; }
}
