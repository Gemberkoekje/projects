using Kluskat.infrastructure.MartenDb;
using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the <see cref="Vasthouding"/> documents of the current household's list.</summary>
public sealed class MartenVasthoudingStore(HuishoudenSessies sessies) : IVasthoudingStore
{
    private readonly HuishoudenSessies sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Vasthouding>> AlleAsync(CancellationToken cancellationToken = default)
    {
        using var session = sessies.LijstLezen();
        return await session.Query<Vasthouding>().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task VervangenAsync(GebruikerId door, IReadOnlyList<Vasthouding> nieuw, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(nieuw);

        return OpslaanAsync((Guid)(Uuid)door, nieuw, cancellationToken);
    }

    private async Task OpslaanAsync(Guid door, IReadOnlyList<Vasthouding> nieuw, CancellationToken cancellationToken)
    {
        using var session = sessies.LijstSchrijven();
        session.DeleteWhere<Vasthouding>(v => v.Door == door);
        session.Store<Vasthouding>(nieuw);
        await session.SaveChangesAsync(cancellationToken);
    }
}
