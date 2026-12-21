namespace Zeef.core.Enums;

/// <summary>What ClamAV said about one file.</summary>
public enum ScanOutcome
{
    /// <summary>Not scanned (yet).</summary>
    None = 0,

    /// <summary>No signature matched.</summary>
    Clean = 1,

    /// <summary>A signature matched: never released.</summary>
    Infected = 2,

    /// <summary>
    /// Too big for clamd, or over one of its limits (<c>Heuristics.Limits.Exceeded.*</c>): not
    /// scanned, so only allowed when its magic bytes say plain data.
    /// </summary>
    Unscannable = 3,

    /// <summary>An encrypted archive or document (<c>Heuristics.Encrypted.*</c>): its content is unknown.</summary>
    Encrypted = 4,
}
