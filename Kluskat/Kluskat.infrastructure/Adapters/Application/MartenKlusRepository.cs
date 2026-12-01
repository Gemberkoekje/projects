using Kluskat.infrastructure.MartenDb;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>
/// Loads and saves klus streams of the current household, and refreshes the <see cref="KlusOverzicht"/>
/// document after every save.
/// </summary>
/// <remarks>
/// The event store reads streams of any household (its schema is single-tenant, see
/// <see cref="MartenOpties"/>), so a klus is only loaded when its overview is in this household. That
/// keeps a hand-made post with someone else's klus id from even reading it.
/// </remarks>
public sealed class MartenKlusRepository(
    KlusRepository repository,
    HuishoudenSessies sessies,
    ILogger<MartenKlusRepository> logger) : IKlusRepository
{
    private readonly KlusRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly HuishoudenSessies sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));
    private readonly ILogger<MartenKlusRepository> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public async Task<Result<Klus>> LadenAsync(KlusId id, CancellationToken cancellationToken = default)
    {
        if (id != KlusId.Empty)
        {
            using var session = sessies.LijstLezen();
            if (await session.LoadAsync<KlusOverzicht>((Guid)(Uuid)id, cancellationToken) is null)
            {
                return Result.WithMessages<Klus>(ValidationMessage.Error("Deze klus bestaat niet (meer)."));
            }
        }

        return await repository.LadenAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result> OpslaanAsync(Klus klus, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(klus);

        return AppendAsync(klus, cancellationToken);
    }

    private async Task<Result> AppendAsync(Klus klus, CancellationToken cancellationToken)
    {
        var appended = await repository.OpslaanAsync(klus, cancellationToken);
        if (!appended.IsValid)
        {
            return appended;
        }

        try
        {
            using var session = sessies.LijstSchrijven();
            session.Store(KlusOverzicht.Van(klus));
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The events landed; only the document is behind, until the next save of this klus.
            logger.LogError(exception, "Leesmodel van klus {KlusId} niet bijgewerkt.", klus.Id);
        }

        return appended;
    }
}
