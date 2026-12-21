namespace Zeef.infrastructure.MartenDb;

/// <summary>The Marten-free view on an event store, so the repository can be tested in memory.</summary>
public interface IEventStore
{
    /// <summary>Appends events, failing when the stream is no longer at <paramref name="expectedVersion"/>.</summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="expectedVersion">The version the caller loaded.</param>
    /// <param name="events">The new events.</param>
    /// <param name="cancellationToken">Cancels the append.</param>
    /// <returns>OK, or a message on a concurrency clash.</returns>
    Task<Result> AppendAsync(Guid streamId, long expectedVersion, IReadOnlyCollection<object> events, CancellationToken cancellationToken = default);

    /// <summary>Loads a whole stream.</summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The events, oldest first; empty for an unknown stream.</returns>
    Task<IReadOnlyList<object>> LoadAsync(Guid streamId, CancellationToken cancellationToken = default);
}
