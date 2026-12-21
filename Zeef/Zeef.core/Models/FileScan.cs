namespace Zeef.core.Models;

/// <summary>What sieve 4 found out about one downloaded file.</summary>
public sealed record FileScan
{
    /// <summary>The path inside the torrent, with forward slashes.</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>The size in bytes.</summary>
    public long Size { get; init; }

    /// <summary>What the file is by its first bytes.</summary>
    public FileKind Kind { get; init; }

    /// <summary>What ClamAV said.</summary>
    public ScanOutcome Outcome { get; init; }

    /// <summary>The signature ClamAV reported, if any (e.g. <c>Win.Trojan.Agent-123</c>).</summary>
    public string Signature { get; init; } = string.Empty;
}
