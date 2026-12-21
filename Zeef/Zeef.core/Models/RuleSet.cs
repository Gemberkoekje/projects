namespace Zeef.core.Models;

/// <summary>
/// The adjustable rules of the software path (the Regels page): which indexer is trusted how far,
/// the words and names that get a release rejected or preferred, and the score thresholds. The
/// safety rules (forbidden file types, double extensions, the virus scan) are not in here: they
/// can't be switched off (DESIGN.md 4.6).
/// </summary>
public sealed record RuleSet
{
    /// <summary>The starting rules: every indexer open until rated, the design's words and weights.</summary>
    public static RuleSet Default { get; } = new();

    /// <summary>The trust tier per Prowlarr indexer id. An indexer that isn't listed is open.</summary>
    public IReadOnlyDictionary<int, IndexerTier> Tiers { get; init; } = new Dictionary<int, IndexerTier>();

    /// <summary>Words that reject a release when its title contains them, ignoring case.</summary>
    public IReadOnlyList<string> BlockedWords { get; init; } = ["password", "survey", "unlock", "free download", ".lnk"];

    /// <summary>Uploaders and release groups that earn a bonus.</summary>
    public IReadOnlyList<string> Allowlist { get; init; } = [];

    /// <summary>Uploaders and release groups that reject a release.</summary>
    public IReadOnlyList<string> Blocklist { get; init; } = [];

    /// <summary>Fewer seeders than this rejects a release.</summary>
    public int MinimumSeeders { get; init; } = 5;

    /// <summary>A score of at least this shows green.</summary>
    public int GreenFrom { get; init; } = 50;

    /// <summary>A score of at least this shows orange; anything lower is behind "Toon meer".</summary>
    public int OrangeFrom { get; init; } = 25;

    /// <summary>The tier of an indexer; an unrated one is <see cref="IndexerTier.Open"/>.</summary>
    /// <param name="indexerId">Prowlarr's id of the indexer.</param>
    /// <returns>Its tier.</returns>
    public IndexerTier TierOf(int indexerId)
        => Tiers.TryGetValue(indexerId, out var tier) && tier != IndexerTier.None ? tier : IndexerTier.Open;
}
