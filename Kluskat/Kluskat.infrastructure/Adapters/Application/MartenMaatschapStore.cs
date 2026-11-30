using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the <see cref="Maatschap"/> documents. They belong to no household, so the sessions are untenanted.</summary>
public sealed class MartenMaatschapStore(IDocumentStore store) : IMaatschapStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Maatschap>> VanAsync(GebruikerId gebruiker, CancellationToken cancellationToken = default)
    {
        var id = (Guid)(Uuid)gebruiker;

        using var session = store.QuerySession();
        return await session.Query<Maatschap>().Where(m => m.A == id || m.B == id).OrderBy(m => m.Sinds).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task ToevoegenAsync(Maatschap maatschap, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(maatschap);

        return StoreAsync(maatschap, cancellationToken);
    }

    private async Task StoreAsync(Maatschap maatschap, CancellationToken cancellationToken)
    {
        using var session = store.LightweightSession();
        session.Store(maatschap);
        await session.SaveChangesAsync(cancellationToken);
    }
}
