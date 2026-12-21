using JasperFx.Events;
using Marten;

namespace Zeef.infrastructure.MartenDb;

/// <summary>Marten's event store behind <see cref="IEventStore"/>.</summary>
public sealed class MartenEventStore(IDocumentStore store) : IEventStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public Task<Result> AppendAsync(Guid streamId, long expectedVersion, IReadOnlyCollection<object> events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        return events.Count == 0 ? Task.FromResult(Result.OK) : AppendEventsAsync(streamId, expectedVersion, events, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<object>> LoadAsync(Guid streamId, CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var stream = await session.Events.FetchStreamAsync(streamId, token: cancellationToken);
        return [.. stream.Select(e => e.Data)];
    }

    private async Task<Result> AppendEventsAsync(Guid streamId, long expectedVersion, IReadOnlyCollection<object> events, CancellationToken cancellationToken)
    {
        try
        {
            await using var session = store.LightweightSession();
            var stream = session.Events.Append(streamId, events.AsEnumerable());
            stream.ExpectedVersionOnServer = expectedVersion;
            await session.SaveChangesAsync(cancellationToken);
            return Result.OK;
        }
        catch (EventStreamUnexpectedMaxEventIdException)
        {
            // The worker and a button on a page can race for the same download.
            return Result.WithMessages(ValidationMessage.Error("Deze download is net al bijgewerkt. Probeer het opnieuw."));
        }
    }
}
