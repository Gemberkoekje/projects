namespace GemberFit.test.TestHelpers;

/// <summary>An <see cref="IHealthDataStore"/> in memory, with the Marten store's rules.</summary>
internal sealed class InMemoryHealthDataStore : IHealthDataStore
{
    private readonly Dictionary<string, HealthRecord> records = new Dictionary<string, HealthRecord>(StringComparer.Ordinal);
    private readonly Dictionary<string, StepsHour> hours = new Dictionary<string, StepsHour>(StringComparer.Ordinal);

    public IReadOnlyCollection<HealthRecord> Records => records.Values;

    public IReadOnlyCollection<StepsHour> Hours => hours.Values;

    /// <summary>How often <see cref="SaveAsync"/> ran.</summary>
    public int Saves { get; private set; }

    public Task<Result> SaveAsync(HealthDataBatch batch, CancellationToken cancellationToken = default)
    {
        foreach (var record in batch.Records)
        {
            records[record.Id] = record;
        }

        foreach (var hour in batch.StepHours)
        {
            hours[hour.Id] = hour;
        }

        foreach (var id in batch.DeletedIds)
        {
            records.Remove(id);
        }

        Saves++;
        return Task.FromResult(Result.OK);
    }

    public Task<IReadOnlyList<RecordTypeStatus>> StatusAsync(CancellationToken cancellationToken = default)
    {
        RecordType[] kinds = [RecordType.HeartRate, RecordType.RestingHeartRate, RecordType.HeartRateVariability, RecordType.Sleep, RecordType.Exercise];
        var status = kinds
            .Select(StatusOf)
            .Append(new RecordTypeStatus
            {
                Type = RecordType.Steps,
                Count = hours.Count,
                Latest = hours.Count == 0 ? default : hours.Values.MaxBy(hour => hour.Start).LastStepEnd(),
            })
            .ToArray();

        return Task.FromResult<IReadOnlyList<RecordTypeStatus>>(status);
    }

    public Task<HealthHistory> HistoryAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new HealthHistory
        {
            HeartRates = records.Values.OfType<HeartRate>().ToArray(),
            SleepSessions = records.Values.OfType<SleepSession>().ToArray(),
            StepHours = hours.Values.ToArray(),
        });

    private RecordTypeStatus StatusOf(RecordType type)
    {
        var ofType = records.Values.Where(record => record.Type == type).ToArray();
        return new RecordTypeStatus { Type = type, Count = ofType.Length, Latest = ofType.Length == 0 ? default : ofType.Max(record => record.End) };
    }
}
