using Kluskat.infrastructure.MartenDb;
using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Reads the <see cref="KlusOverzicht"/> documents of the current household's list.</summary>
public sealed class MartenKlusOverzichtStore(HuishoudenSessies sessies) : IKlusOverzichtStore
{
    private readonly HuishoudenSessies sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));

    /// <inheritdoc />
    public async Task<IReadOnlyList<KlusOverzicht>> ActieveAsync(CancellationToken cancellationToken = default)
    {
        using var session = sessies.LijstLezen();
        return await session.Query<KlusOverzicht>().Where(k => !k.Geschrapt).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<KlusOverzicht>> AlleAsync(CancellationToken cancellationToken = default)
    {
        using var session = sessies.LijstLezen();
        return await session.Query<KlusOverzicht>().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<KlusOverzicht>> LadenAsync(KlusId id, CancellationToken cancellationToken = default)
    {
        using var session = sessies.LijstLezen();
        var document = await session.LoadAsync<KlusOverzicht>((Guid)(Uuid)id, cancellationToken);

        return document is null
            ? Result.WithMessages<KlusOverzicht>(ValidationMessage.Error("Deze klus bestaat niet (meer)."))
            : Result.For(document);
    }

    /// <inheritdoc />
    public async Task<bool> HeeftKlussenAsync(CancellationToken cancellationToken = default)
    {
        using var session = sessies.LijstLezen();
        return await session.Query<KlusOverzicht>().AnyAsync(cancellationToken);
    }
}
