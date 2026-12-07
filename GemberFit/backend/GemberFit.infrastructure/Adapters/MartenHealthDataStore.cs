using Marten;

namespace GemberFit.infrastructure.Adapters;

/// <summary>Keeps Health Connect records and hours of steps in Marten, one batch per transaction.</summary>
public sealed class MartenHealthDataStore(IDocumentStore store) : IHealthDataStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public Task<Result> SaveAsync(HealthDataBatch batch, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);

        return StoreAsync(batch, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RecordTypeStatus>> StatusAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        return
        [
            await StatusOfAsync<HeartRate>(session, RecordType.HeartRate, cancellationToken),
            await StatusOfAsync<RestingHeartRate>(session, RecordType.RestingHeartRate, cancellationToken),
            await StatusOfAsync<HeartRateVariability>(session, RecordType.HeartRateVariability, cancellationToken),
            await StatusOfAsync<SleepSession>(session, RecordType.Sleep, cancellationToken),
            await StatusOfAsync<ExerciseSession>(session, RecordType.Exercise, cancellationToken),
            await StepsStatusAsync(session, cancellationToken),
        ];
    }

    /// <inheritdoc />
    public async Task<HealthHistory> HistoryAsync(CancellationToken cancellationToken = default)
    {
        // Marten leaves out the records deleted in Health Connect (soft deletes).
        await using var session = store.QuerySession();
        return new HealthHistory
        {
            HeartRates = await session.Query<HeartRate>().ToListAsync(cancellationToken),
            SleepSessions = await session.Query<SleepSession>().ToListAsync(cancellationToken),
            StepHours = await session.Query<StepsHour>().ToListAsync(cancellationToken),
        };
    }

    private async Task<Result> StoreAsync(HealthDataBatch batch, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();

        // Stored as objects, so that each record lands as its own sub class.
        session.StoreObjects(batch.Records);
        session.StoreObjects(batch.StepHours);

        foreach (var id in batch.DeletedIds)
        {
            session.Delete<HealthRecord>(id);
        }

        await session.SaveChangesAsync(cancellationToken);
        return Result.OK;
    }

    private static async Task<RecordTypeStatus> StatusOfAsync<T>(IQuerySession session, RecordType type, CancellationToken cancellationToken)
        where T : HealthRecord
    {
        var count = await session.Query<T>().CountAsync(cancellationToken);
        var latest = count == 0
            ? default
            : (await session.Query<T>().OrderByDescending(x => x.End).FirstAsync(cancellationToken)).End;

        return new RecordTypeStatus { Type = type, Count = count, Latest = latest };
    }

    private static async Task<RecordTypeStatus> StepsStatusAsync(IQuerySession session, CancellationToken cancellationToken)
    {
        var count = await session.Query<StepsHour>().CountAsync(cancellationToken);
        var latest = count == 0
            ? default
            : (await session.Query<StepsHour>().OrderByDescending(x => x.Start).FirstAsync(cancellationToken)).LastStepEnd();

        return new RecordTypeStatus { Type = RecordType.Steps, Count = count, Latest = latest };
    }
}
