using Marten;

namespace Klaverjas.infrastructure.Adapters.Application;

/// <summary>
/// An evening as it was before it was saved again (D8). Nothing reads these yet; they are there so a
/// correction can always be traced or undone by hand.
/// </summary>
public sealed record AvondVersie
{
    /// <summary>The document identity.</summary>
    public Guid Id { get; init; }

    /// <summary>The evening.</summary>
    public DateOnly Datum { get; init; }

    /// <summary>When this version was replaced (UTC).</summary>
    public DateTime VervangenOp { get; init; }

    /// <summary>The results as they were.</summary>
    public IReadOnlyList<Uitslag> Uitslagen { get; init; } = [];
}

/// <summary>
/// Keeps the evenings as <see cref="Avond"/> documents, every replaced one as an <see cref="AvondVersie"/>
/// and every removed one as a <see cref="WeggehaaldeAvond"/>.
/// </summary>
public sealed class MartenAvondStore(IDocumentStore store) : IAvondStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Avond>> AllesAsync(CancellationToken cancellationToken = default)
    {
        using var session = store.QuerySession();
        return await session.Query<Avond>().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<Avond>> LadenAsync(DateOnly datum, CancellationToken cancellationToken = default)
    {
        using var session = store.QuerySession();
        var avond = await session.LoadAsync<Avond>(Avond.IdVan(datum), cancellationToken);
        return avond is null
            ? Result.WithMessages<Avond>(ValidationMessage.Error("Die avond is nog niet ingevuld."))
            : Result.For(avond);
    }

    /// <inheritdoc />
    public Task OpslaanAsync(Avond avond, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(avond);

        return StoreAsync(avond, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WeggehaaldeAvond>> WeggehaaldAsync(CancellationToken cancellationToken = default)
    {
        using var session = store.QuerySession();
        return await session.Query<WeggehaaldeAvond>().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task WeghalenAsync(WeggehaaldeAvond avond, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(avond);

        return VerplaatsenAsync(avond, cancellationToken);
    }

    /// <inheritdoc />
    public Task TerugzettenAsync(Avond avond, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(avond);

        return HerstellenAsync(avond, cancellationToken);
    }

    private async Task VerplaatsenAsync(WeggehaaldeAvond avond, CancellationToken cancellationToken)
    {
        using var session = store.LightweightSession();

        // The same date removed before (and entered again since): that older one becomes a version.
        var eerder = await session.LoadAsync<WeggehaaldeAvond>(avond.Id, cancellationToken);
        if (eerder is not null)
        {
            session.Store(new AvondVersie { Id = Guid.NewGuid(), Datum = eerder.Datum, VervangenOp = Clock.UtcNow(), Uitslagen = eerder.Uitslagen });
        }

        session.Store(avond);
        session.Delete<Avond>(avond.Id);
        await session.SaveChangesAsync(cancellationToken);
    }

    private async Task HerstellenAsync(Avond avond, CancellationToken cancellationToken)
    {
        using var session = store.LightweightSession();
        session.Store(avond);
        session.Delete<WeggehaaldeAvond>(avond.Id);
        await session.SaveChangesAsync(cancellationToken);
    }

    private async Task StoreAsync(Avond avond, CancellationToken cancellationToken)
    {
        using var session = store.LightweightSession();

        var vorige = await session.LoadAsync<Avond>(avond.Id, cancellationToken);
        if (vorige is not null)
        {
            session.Store(new AvondVersie { Id = Guid.NewGuid(), Datum = vorige.Datum, VervangenOp = Clock.UtcNow(), Uitslagen = vorige.Uitslagen });
        }

        session.Store(avond);
        await session.SaveChangesAsync(cancellationToken);
    }
}
