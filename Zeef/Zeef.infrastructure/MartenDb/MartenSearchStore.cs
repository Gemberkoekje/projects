using Marten;

namespace Zeef.infrastructure.MartenDb;

/// <summary>Keeps searches for a day: long enough to choose a result, short enough to stay small.</summary>
public sealed class MartenSearchStore(IDocumentStore store) : ISearchStore
{
    /// <summary>How long a search can be chosen from.</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public Task SaveAsync(SoftwareSearch search, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(search);

        return StoreAsync(search, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<SoftwareSearch>> LatestAsync(string query, Category category, CancellationToken cancellationToken = default)
    {
        var expired = StoredTime.Of(Clock.UtcNow() - Lifetime);
        await using var session = store.QuerySession();
        var search = await session.Query<SoftwareSearch>()
            .Where(s => s.Query == query && s.Category == category && s.When >= expired)
            .OrderByDescending(s => s.When)
            .FirstOrDefaultAsync(cancellationToken);

        return search is null
            ? Result.WithMessages<SoftwareSearch>(ValidationMessage.Error("Die zoekopdracht is verlopen."))
            : search;
    }

    private async Task StoreAsync(SoftwareSearch search, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        var expired = StoredTime.Of(search.When - Lifetime);
        session.DeleteWhere<SoftwareSearch>(s => s.When < expired);
        session.Store(search);
        await session.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<SoftwareSearch>> LoadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var search = await session.LoadAsync<SoftwareSearch>(id, cancellationToken);
        return search is null
            ? Result.WithMessages<SoftwareSearch>(ValidationMessage.Error("Die zoekopdracht is verlopen. Zoek opnieuw."))
            : search;
    }
}
