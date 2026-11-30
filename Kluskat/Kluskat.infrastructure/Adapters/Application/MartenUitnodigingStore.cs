using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the <see cref="Uitnodiging"/> documents. They belong to no household, so the sessions are untenanted.</summary>
public sealed class MartenUitnodigingStore(IDocumentStore store) : IUitnodigingStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<Result<Uitnodiging>> LadenAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return Result.WithMessages<Uitnodiging>(ValidationMessage.Error("Geen uitnodiging opgegeven."));
        }

        using var session = store.QuerySession();
        var uitnodiging = await session.LoadAsync<Uitnodiging>(token, cancellationToken);

        return uitnodiging is null
            ? Result.WithMessages<Uitnodiging>(ValidationMessage.Error("Deze uitnodiging bestaat niet."))
            : Result.For(uitnodiging);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Uitnodiging>> VanAsync(GebruikerId van, CancellationToken cancellationToken = default)
    {
        var id = (Guid)(Uuid)van;

        using var session = store.QuerySession();
        return await session.Query<Uitnodiging>().Where(u => u.Van == id).OrderByDescending(u => u.AangemaaktOp).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task OpslaanAsync(Uitnodiging uitnodiging, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uitnodiging);

        return StoreAsync(uitnodiging, cancellationToken);
    }

    private async Task StoreAsync(Uitnodiging uitnodiging, CancellationToken cancellationToken)
    {
        using var session = store.LightweightSession();
        session.Store(uitnodiging);
        await session.SaveChangesAsync(cancellationToken);
    }
}
