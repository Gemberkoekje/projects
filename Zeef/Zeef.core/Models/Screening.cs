namespace Zeef.core.Models;

/// <summary>One reason a release scored points, or lost them.</summary>
public sealed record ScoreLine
{
    /// <summary>Why, in Dutch, for the screen.</summary>
    public required string Reason { get; init; }

    /// <summary>How many points; negative for a penalty.</summary>
    public required int Points { get; init; }
}

/// <summary>A release that passed the hard rejects of sieve 2, with its score.</summary>
public sealed record RankedRelease
{
    /// <summary>The best copy of the release (highest tier, most seeders).</summary>
    public required Release Release { get; init; }

    /// <summary>The total.</summary>
    public required int Score { get; init; }

    /// <summary>How the total came about.</summary>
    public required IReadOnlyList<ScoreLine> Lines { get; init; }

    /// <summary>How it is shown.</summary>
    public required Badge Badge { get; init; }

    /// <summary>The other indexers that list the same info-hash.</summary>
    public IReadOnlyList<string> AlsoOn { get; init; } = [];
}

/// <summary>A release that failed sieve 2, with every reason, for "Afgekeurd (waarom?)".</summary>
public sealed record RejectedRelease
{
    /// <summary>The release.</summary>
    public required Release Release { get; init; }

    /// <summary>Why, in Dutch.</summary>
    public required IReadOnlyList<string> Reasons { get; init; }
}

/// <summary>The outcome of sieve 2 for one search.</summary>
public sealed record Screening
{
    /// <summary>Best first.</summary>
    public required IReadOnlyList<RankedRelease> Accepted { get; init; }

    /// <summary>In the order they came in.</summary>
    public required IReadOnlyList<RejectedRelease> Rejected { get; init; }
}

/// <summary>The outcome of sieve 3 for one torrent's file list.</summary>
public sealed record FileListVerdict
{
    /// <summary>Whether the payload may be downloaded.</summary>
    public bool Accepted { get; init; }

    /// <summary>Why it was rejected, in Dutch; empty when accepted.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>The indexes of the files that are never downloaded (ads, shortcuts).</summary>
    public IReadOnlyList<int> Deselected { get; init; } = [];
}

/// <summary>The outcome of sieve 4 for a finished download.</summary>
public sealed record ScanVerdict
{
    /// <summary>Whether everything may go into the library.</summary>
    public bool Clean { get; init; }

    /// <summary>
    /// Whether a quarantined release may still be released by hand ("Toch vrijgeven"): never after
    /// a ClamAV hit.
    /// </summary>
    public bool Releasable { get; init; }

    /// <summary>Why it went to quarantine, in Dutch; empty when clean.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];
}
