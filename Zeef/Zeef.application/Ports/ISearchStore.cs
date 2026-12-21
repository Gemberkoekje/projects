namespace Zeef.application.Ports;

/// <summary>
/// Keeps recent searches, so "Downloaden" can name a result by its search and place instead of
/// posting the whole release back.
/// </summary>
public interface ISearchStore
{
    /// <summary>Stores a search.</summary>
    /// <param name="search">The search and its screening.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task.</returns>
    Task SaveAsync(SoftwareSearch search, CancellationToken cancellationToken = default);

    /// <summary>Loads a search.</summary>
    /// <param name="id">The search.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The search, or a message when it is unknown or expired.</returns>
    Task<Result<SoftwareSearch>> LoadAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Loads the newest search for a query, to find the next result after a rejected one.</summary>
    /// <param name="query">The query, as it was searched.</param>
    /// <param name="category">Software or games.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The newest search that hasn't expired, or a message when there is none.</returns>
    Task<Result<SoftwareSearch>> LatestAsync(string query, Category category, CancellationToken cancellationToken = default);
}
