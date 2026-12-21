namespace Zeef.application.Queries;

/// <summary>
/// "Probeer de volgende" (DESIGN.md 7.2): after a release is rejected, the best result of the same
/// search that nobody tried yet. Only while the search is kept (a day), and never a hidden result.
/// </summary>
public sealed class NextCandidateFinder(ISearchStore searches)
{
    private readonly ISearchStore searches = searches ?? throw new ArgumentNullException(nameof(searches));

    /// <summary>Finds the next result for a rejected download.</summary>
    /// <param name="rejected">The rejected download.</param>
    /// <param name="tried">Every download shown, so results already tried are skipped.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The candidate, or a message when there is none.</returns>
    public Task<Result<Candidate>> FindAsync(DownloadOverview rejected, IReadOnlyCollection<DownloadOverview> tried, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rejected);
        ArgumentNullException.ThrowIfNull(tried);

        return LookUpAsync(rejected, tried, cancellationToken);
    }

    /// <summary>The best visible result of <paramref name="search"/> that isn't one of <paramref name="tried"/>.</summary>
    internal static Result<Candidate> Next(SoftwareSearch search, IReadOnlyCollection<DownloadOverview> tried)
    {
        var sameSearch = tried.Where(t => t.Category == search.Category && t.Query == search.Query).ToArray();
        for (var index = 0; index < search.Accepted.Count; index++)
        {
            var ranked = search.Accepted[index];
            if (ranked.Badge != Badge.Hidden && !sameSearch.Any(t => t.IndexerId == ranked.Release.IndexerId && t.Title == ranked.Release.Title))
            {
                return new Candidate { SearchId = search.Id, Index = index, Release = ranked };
            }
        }

        return Result.WithMessages<Candidate>(ValidationMessage.Error("Er is geen volgende kandidaat meer."));
    }

    private async Task<Result<Candidate>> LookUpAsync(DownloadOverview rejected, IReadOnlyCollection<DownloadOverview> tried, CancellationToken cancellationToken)
    {
        var search = await searches.LatestAsync(rejected.Query, rejected.Category, cancellationToken);
        return search.IsValid ? Next(search.Value, tried) : Result.WithMessages<Candidate>(search.Messages);
    }
}
