namespace Zeef.application.Commands;

/// <summary>
/// Asks Prowlarr, runs sieve 2 over the answer and keeps the search, so a result can be chosen by
/// its place. Blocked indexers are never asked.
/// </summary>
public sealed class SearchSoftwareHandler(
    IIndexerSearch search,
    IRuleSetStore rules,
    ISearchStore searches,
    ILogger<SearchSoftwareHandler> logger)
{
    private readonly IIndexerSearch search = search ?? throw new ArgumentNullException(nameof(search));
    private readonly IRuleSetStore rules = rules ?? throw new ArgumentNullException(nameof(rules));
    private readonly ISearchStore searches = searches ?? throw new ArgumentNullException(nameof(searches));
    private readonly ILogger<SearchSoftwareHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">What to look for.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The stored search, or the messages that stopped it.</returns>
    public Task<Result<SoftwareSearch>> HandleAsync(SearchSoftware command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return SearchAsync(command, cancellationToken);
    }

    private async Task<Result<SoftwareSearch>> SearchAsync(SearchSoftware command, CancellationToken cancellationToken)
    {
        var query = (command.Query ?? string.Empty).Trim();
        if (query.Length == 0)
        {
            return Result.WithMessages<SoftwareSearch>(ValidationMessage.Error("Waar zoek je naar?"));
        }

        if (command.Category == Category.None)
        {
            return Result.WithMessages<SoftwareSearch>(ValidationMessage.Error("Kies software of games."));
        }

        var ruleSet = await rules.LoadAsync(cancellationToken);
        var indexers = await search.IndexersAsync(cancellationToken);
        if (!indexers.IsValid)
        {
            return Result.WithMessages<SoftwareSearch>(indexers.Messages);
        }

        var asked = indexers.Value
            .Where(i => i.Enabled && ruleSet.TierOf(i.Id) != IndexerTier.Blocked)
            .ToArray();
        if (asked.Length == 0)
        {
            return Result.WithMessages<SoftwareSearch>(ValidationMessage.Error("Er staat geen indexer aan die mag zoeken."));
        }

        // One request per indexer, side by side: an indexer that doesn't answer becomes a warning
        // instead of costing the whole search.
        var answers = await Task.WhenAll(asked.Select(i => search.SearchAsync(query, command.Category, [i.Id], cancellationToken)));
        var found = new List<Release>();
        var warnings = new List<string>();
        for (var i = 0; i < asked.Length; i++)
        {
            if (answers[i].IsValid)
            {
                found.AddRange(answers[i].Value);
            }
            else
            {
                warnings.Add($"{asked[i].Name} antwoordde niet; de rest is wel doorzocht. ({answers[i].Reasons()})");
            }
        }

        if (warnings.Count == asked.Length)
        {
            return Result.WithMessages<SoftwareSearch>(answers.SelectMany(a => a.Messages).Take(1));
        }

        var now = Clock.UtcNow();
        var screening = ReleaseScreen.Screen(found, ruleSet, now);
        var result = new SoftwareSearch
        {
            Id = Guid.NewGuid(),
            Query = query,
            Category = command.Category,
            When = now,
            Accepted = screening.Accepted,
            Rejected = screening.Rejected,
            Warnings = warnings,
            Searched = asked.Length,
        };

        await searches.SaveAsync(result, cancellationToken);
        logger.LogInformation(
            "Searched {Category} for {Query}: {Accepted} accepted, {Rejected} rejected",
            command.Category,
            query,
            screening.Accepted.Count,
            screening.Rejected.Count);

        return result;
    }
}
