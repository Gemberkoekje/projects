using Qowaiv.DomainModel;

namespace Zeef.infrastructure.MartenDb;

/// <summary>Replays and appends <see cref="SoftwareDownload"/> streams; knows nothing about read models.</summary>
public sealed class SoftwareDownloadStreams(IEventStore eventStore)
{
    private readonly IEventStore eventStore = eventStore ?? throw new ArgumentNullException(nameof(eventStore));

    /// <summary>Replays a download.</summary>
    /// <param name="id">The download.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The download, or a message when it doesn't exist.</returns>
    public async Task<Result<SoftwareDownload>> LoadAsync(SoftwareDownloadId id, CancellationToken cancellationToken = default)
    {
        if (id == SoftwareDownloadId.Empty)
        {
            return Result.WithMessages<SoftwareDownload>(ValidationMessage.Error("Geen download opgegeven."));
        }

        var events = await eventStore.LoadAsync((Guid)(Uuid)id, cancellationToken);
        if (events.Count == 0)
        {
            return Result.WithMessages<SoftwareDownload>(ValidationMessage.Error("Deze download bestaat niet."));
        }

        var buffer = EventBuffer.FromStorage(id, events, e => e);
        return Aggregate.FromStorage<SoftwareDownload, SoftwareDownloadId>(buffer);
    }

    /// <summary>Appends the buffered events of a download.</summary>
    /// <param name="download">The download.</param>
    /// <param name="cancellationToken">Cancels the append.</param>
    /// <returns>OK, or a message on a concurrency clash.</returns>
    public Task<Result> SaveAsync(SoftwareDownload download, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(download);

        return AppendAsync(download, cancellationToken);
    }

    private async Task<Result> AppendAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var result = await eventStore.AppendAsync(
            (Guid)(Uuid)download.Id,
            download.Buffer.CommittedVersion,
            [.. download.Buffer.Uncommitted],
            cancellationToken);

        if (result.IsValid)
        {
            download.MarkAllAsCommitted();
        }

        return result;
    }
}
