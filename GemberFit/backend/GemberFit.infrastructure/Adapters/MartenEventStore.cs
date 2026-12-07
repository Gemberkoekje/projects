using Marten;

namespace GemberFit.infrastructure.Adapters;

/// <summary>Keeps the training events in Marten, keyed by the phone's ids.</summary>
public sealed class MartenEventStore(IDocumentStore store) : IEventStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public Task<Result> SaveAsync(TrainingEvents events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        return StoreAsync(events, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<TrainingEvents> HistoryAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var sessions = await session.Query<SessionLog>().OrderBy(log => log.StartedAt).ToListAsync(cancellationToken);
        var fines = await session.Query<FeelFine>().OrderBy(fine => fine.At).ToListAsync(cancellationToken);
        return new TrainingEvents { Sessions = sessions, FeelFines = fines };
    }

    private async Task<Result> StoreAsync(TrainingEvents events, CancellationToken cancellationToken)
    {
        // One transaction: the phone drops its queue only when all of it is stored (D43).
        await using var session = store.LightweightSession();
        if (events.Sessions.Count > 0)
        {
            session.Store(events.Sessions.ToArray());
        }

        if (events.FeelFines.Count > 0)
        {
            session.Store(events.FeelFines.ToArray());
        }

        await session.SaveChangesAsync(cancellationToken);
        return Result.OK;
    }
}
