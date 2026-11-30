using Kluskat.infrastructure.MartenDb;
using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>
/// The one adapter that opens another household's tenant: read-only, only the completion log and the
/// profile. The application checks the pair before it asks (see <see cref="IMaatjeInzage"/>).
/// </summary>
public sealed class MartenMaatjeInzage(IDocumentStore store) : IMaatjeInzage
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Voltooiing>> VoltooiingenAsync(GebruikerId maatje, CancellationToken cancellationToken = default)
    {
        using var session = Sessie(maatje);
        return await session.Query<Voltooiing>().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Profiel> ProfielAsync(GebruikerId maatje, CancellationToken cancellationToken = default)
    {
        using var session = Sessie(maatje);
        return await session.LoadAsync<Profiel>(Profiel.HuidigeId, cancellationToken) ?? new Profiel();
    }

    private IQuerySession Sessie(GebruikerId maatje)
    {
        if (maatje == GebruikerId.Empty)
        {
            throw new ArgumentException("A maatje's account is needed.", nameof(maatje));
        }

        return store.QuerySession(HuishoudenSessies.TenantVan(maatje));
    }
}
