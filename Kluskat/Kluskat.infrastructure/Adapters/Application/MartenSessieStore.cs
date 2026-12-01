using Kluskat.infrastructure.MartenDb;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the signed-in account's own <see cref="Sessie"/> document: skips are personal.</summary>
public sealed class MartenSessieStore(HuishoudenSessies sessies) : ISessieStore
{
    private readonly HuishoudenSessies sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));

    /// <inheritdoc />
    public async Task<Sessie> LadenAsync(CancellationToken cancellationToken = default)
    {
        using var session = sessies.EigenLezen();
        return await session.LoadAsync<Sessie>(Sessie.HuidigeId, cancellationToken) ?? new Sessie();
    }

    /// <inheritdoc />
    public Task OpslaanAsync(Sessie sessie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sessie);

        return StoreAsync(sessie, cancellationToken);
    }

    private async Task StoreAsync(Sessie sessie, CancellationToken cancellationToken)
    {
        using var session = sessies.EigenSchrijven();
        session.Store(sessie);
        await session.SaveChangesAsync(cancellationToken);
    }
}
