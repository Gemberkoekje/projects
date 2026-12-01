using JasperFx.Events;

namespace Kluskat.infrastructure.MartenDb;

/// <summary>
/// Marten's event store behind <see cref="IEventStore{TId}"/>, writing as the current household: a new
/// stream belongs to it, and Marten refuses an append to a stream of another household.
/// </summary>
public sealed class MartenEventStore(HuishoudenSessies sessies) : IEventStore<Uuid>
{
    private readonly HuishoudenSessies sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));

    /// <inheritdoc />
    public Task<Result> SaveEventsAsync(Uuid aggregateId, long expectedVersion, IEnumerable<object> events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        return AppendAsync(aggregateId, expectedVersion, [.. events], cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<object>> LoadEventsAsync(Uuid aggregateId, CancellationToken cancellationToken = default)
    {
        using var session = sessies.LijstLezen();

        var stream = await session.Events.FetchStreamAsync((Guid)aggregateId, token: cancellationToken);
        return [.. stream.Select(e => e.Data)];
    }

    private async Task<Result> AppendAsync(Uuid aggregateId, long expectedVersion, object[] buffered, CancellationToken cancellationToken)
    {
        if (buffered.Length == 0)
        {
            return Result.OK;
        }

        try
        {
            using var session = sessies.LijstSchrijven();

            var stream = session.Events.Append((Guid)aggregateId, buffered);
            stream.ExpectedVersionOnServer = expectedVersion;

            await session.SaveChangesAsync(cancellationToken);
            return Result.OK;
        }
        catch (EventStreamUnexpectedMaxEventIdException)
        {
            // One user, but two devices: a double tap on the phone and the laptop can still race.
            return Result.WithMessages(ValidationMessage.Error("Deze klus is net al bijgewerkt. Ververs de pagina en probeer het opnieuw."));
        }
    }
}
