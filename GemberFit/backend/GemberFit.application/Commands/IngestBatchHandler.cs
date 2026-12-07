namespace GemberFit.application.Commands;

/// <summary>
/// Stores an upload from the phone, all of it or nothing. Uploading the same batch again changes
/// nothing but the received time, so the phone can retry freely. A batch that stored anything asks
/// for a recompute (PLAN.md D31).
/// </summary>
public sealed class IngestBatchHandler(IHealthDataStore store, IModelTrigger trigger, ILogger<IngestBatchHandler> logger)
{
    private readonly IHealthDataStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly IModelTrigger trigger = trigger ?? throw new ArgumentNullException(nameof(trigger));
    private readonly ILogger<IngestBatchHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The upload.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was stored, or why the batch was refused.</returns>
    public Task<Result<IngestReceipt>> HandleAsync(IngestBatch command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return IngestAsync(command, cancellationToken);
    }

    private async Task<Result<IngestReceipt>> IngestAsync(IngestBatch command, CancellationToken cancellationToken)
    {
        var receivedOn = new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero);
        var messages = new List<IValidationMessage>();

        var records = new List<HealthRecord>();
        foreach (var record in command.Records ?? [])
        {
            var shape = record.Validate();
            messages.AddRange(shape.Messages);
            records.Add(record with { ReceivedOn = receivedOn });
        }

        var hours = new List<StepsHour>();
        foreach (var upload in command.StepHours ?? [])
        {
            var hour = StepsHour.Create(upload.Start, upload.Minutes, receivedOn);
            messages.AddRange(hour.Messages);
            if (hour.IsValid)
            {
                hours.Add(hour.Value);
            }
        }

        var refused = Result.WithMessages(messages);
        if (!refused.IsValid)
        {
            logger.LogWarning(
                "Upload refused with {Errors} errors, the first: {FirstError}",
                refused.Errors.Count(),
                refused.Errors.First().Message);
            return Result.WithMessages<IngestReceipt>(messages);
        }

        var batch = new HealthDataBatch
        {
            Records = LastPerId(records, record => record.Id),
            StepHours = LastPerId(hours, hour => hour.Id),
            DeletedIds = (command.Deleted ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray(),
        };

        var saved = await store.SaveAsync(batch, cancellationToken);
        if (!saved.IsValid)
        {
            return Result.WithMessages<IngestReceipt>(saved.Messages);
        }

        logger.LogInformation(
            "Stored {Records} records, {StepHours} hours of steps and {Deleted} deletions.",
            batch.Records.Count,
            batch.StepHours.Count,
            batch.DeletedIds.Count);

        if (batch.Records.Count + batch.StepHours.Count + batch.DeletedIds.Count > 0)
        {
            trigger.Request();
        }

        return new IngestReceipt
        {
            Records = batch.Records.Count,
            StepHours = batch.StepHours.Count,
            Deleted = batch.DeletedIds.Count,
        };
    }

    /// <summary>A batch may hold the same record twice (changed twice since the last sync): the last one counts.</summary>
    private static T[] LastPerId<T>(IEnumerable<T> items, Func<T, string> id)
        => items.GroupBy(id, StringComparer.Ordinal).Select(group => group.Last()).ToArray();
}
