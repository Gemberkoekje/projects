namespace Zeef.application.Commands;

/// <summary>The Regels page, saved as a whole.</summary>
public sealed record SaveRules
{
    /// <summary>The tier per Prowlarr indexer id.</summary>
    public IReadOnlyDictionary<int, IndexerTier> Tiers { get; init; } = new Dictionary<int, IndexerTier>();

    /// <summary>Words that reject a release.</summary>
    public IReadOnlyList<string> BlockedWords { get; init; } = [];

    /// <summary>Uploaders and groups that earn points.</summary>
    public IReadOnlyList<string> Allowlist { get; init; } = [];

    /// <summary>Uploaders and groups that reject a release.</summary>
    public IReadOnlyList<string> Blocklist { get; init; } = [];

    /// <summary>Fewer seeders rejects.</summary>
    public int MinimumSeeders { get; init; }

    /// <summary>Green from this score.</summary>
    public int GreenFrom { get; init; }

    /// <summary>Orange from this score.</summary>
    public int OrangeFrom { get; init; }
}
