using Kluskat.infrastructure.MartenDb;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the current household's one <see cref="Profiel"/> document.</summary>
public sealed class MartenProfielStore(HuishoudenSessies sessies) : IProfielStore
{
    private readonly HuishoudenSessies sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));

    /// <inheritdoc />
    public async Task<Profiel> LadenAsync(CancellationToken cancellationToken = default)
    {
        using var session = sessies.Lezen();
        return await session.LoadAsync<Profiel>(Profiel.HuidigeId, cancellationToken) ?? new Profiel();
    }

    /// <inheritdoc />
    public Task OpslaanAsync(Profiel profiel, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profiel);

        return StoreAsync(profiel, cancellationToken);
    }

    private async Task StoreAsync(Profiel profiel, CancellationToken cancellationToken)
    {
        using var session = sessies.Schrijven();
        session.Store(profiel);
        await session.SaveChangesAsync(cancellationToken);
    }
}
