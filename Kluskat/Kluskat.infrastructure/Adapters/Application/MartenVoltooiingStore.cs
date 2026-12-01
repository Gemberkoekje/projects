using Kluskat.infrastructure.MartenDb;
using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the signed-in account's own completion log as <see cref="Voltooiing"/> documents.</summary>
public sealed class MartenVoltooiingStore(HuishoudenSessies sessies) : IVoltooiingStore
{
    private readonly HuishoudenSessies sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));

    /// <inheritdoc />
    public Task ToevoegenAsync(Voltooiing voltooiing, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(voltooiing);

        return StoreAsync(voltooiing, cancellationToken);
    }

    private async Task StoreAsync(Voltooiing voltooiing, CancellationToken cancellationToken)
    {
        using var session = sessies.EigenSchrijven();
        session.Store(voltooiing);
        await session.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task LaatsteVerwijderenAsync(KlusId id, CancellationToken cancellationToken = default)
    {
        var klusId = (Guid)(Uuid)id;

        using var session = sessies.EigenSchrijven();
        var laatste = await session.Query<Voltooiing>()
            .Where(v => v.KlusId == klusId)
            .OrderByDescending(v => v.Op)
            .FirstOrDefaultAsync(cancellationToken);

        if (laatste is not null)
        {
            session.Delete(laatste);
            await session.SaveChangesAsync(cancellationToken);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Voltooiing>> AlleAsync(CancellationToken cancellationToken = default)
    {
        using var session = sessies.EigenLezen();
        return await session.Query<Voltooiing>().ToListAsync(cancellationToken);
    }
}
