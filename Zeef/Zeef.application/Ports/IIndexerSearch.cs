namespace Zeef.application.Ports;

/// <summary>Searches the indexers (Prowlarr) for software and games.</summary>
public interface IIndexerSearch
{
    /// <summary>Lists the indexers, for the trust tiers on the Regels page.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Every indexer, or a message when Prowlarr can't be reached.</returns>
    Task<Result<IReadOnlyList<Indexer>>> IndexersAsync(CancellationToken cancellationToken = default);

    /// <summary>Searches some indexers.</summary>
    /// <param name="query">What to look for.</param>
    /// <param name="category">Software or games: which Torznab categories to search.</param>
    /// <param name="indexerIds">The indexers to ask.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Every result, unfiltered, or a message when Prowlarr can't be reached.</returns>
    Task<Result<IReadOnlyList<Release>>> SearchAsync(string query, Category category, IReadOnlyCollection<int> indexerIds, CancellationToken cancellationToken = default);
}
