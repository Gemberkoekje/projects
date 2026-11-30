using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the <see cref="Aanmoediging"/> documents. They belong to no household, so the sessions are untenanted.</summary>
public sealed class MartenAanmoedigingStore(IDocumentStore store) : IAanmoedigingStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Aanmoediging>> GegevenAsync(GebruikerId van, GebruikerId voor, CancellationToken cancellationToken = default)
    {
        var vanId = (Guid)(Uuid)van;
        var voorId = (Guid)(Uuid)voor;

        using var session = store.QuerySession();
        return await session.Query<Aanmoediging>().Where(a => a.Van == vanId && a.Voor == voorId).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Aanmoediging>> NieuwVoorAsync(GebruikerId voor, CancellationToken cancellationToken = default)
    {
        var voorId = (Guid)(Uuid)voor;

        using var session = store.QuerySession();
        return await session.Query<Aanmoediging>()
            .Where(a => a.Voor == voorId && !a.Gezien)
            .OrderByDescending(a => a.Op)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task OpslaanAsync(IReadOnlyCollection<Aanmoediging> aanmoedigingen, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(aanmoedigingen);

        return StoreAsync(aanmoedigingen, cancellationToken);
    }

    private async Task StoreAsync(IReadOnlyCollection<Aanmoediging> aanmoedigingen, CancellationToken cancellationToken)
    {
        if (aanmoedigingen.Count == 0)
        {
            return;
        }

        using var session = store.LightweightSession();
        session.Store<Aanmoediging>(aanmoedigingen);
        await session.SaveChangesAsync(cancellationToken);
    }
}
