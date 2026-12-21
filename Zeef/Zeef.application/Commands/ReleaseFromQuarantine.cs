namespace Zeef.application.Commands;

/// <summary>"Toch vrijgeven": let a quarantined release into the library after all.</summary>
public sealed record ReleaseFromQuarantine
{
    /// <summary>The download.</summary>
    public SoftwareDownloadId DownloadId { get; init; }
}
