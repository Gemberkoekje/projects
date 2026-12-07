namespace GemberFit.application.Commands;

/// <summary>
/// Stores training events from the phone, all of them or none (PLAN.md D43). Each event is stored
/// by the phone's id, so a resend changes nothing but the received time. Then today's plan is made
/// again (D40), since a session freezes it and an unwell stop or "Ik voel me weer goed" changes it.
/// </summary>
public sealed class SaveEventsHandler(IEventStore store, MakePlanHandler makePlan, ILogger<SaveEventsHandler> logger)
{
    private readonly IEventStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly MakePlanHandler makePlan = makePlan ?? throw new ArgumentNullException(nameof(makePlan));
    private readonly ILogger<SaveEventsHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The events.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was stored, or why the batch was refused.</returns>
    public Task<Result<EventsReceipt>> HandleAsync(SaveEvents command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return SaveAsync(command, cancellationToken);
    }

    private async Task<Result<EventsReceipt>> SaveAsync(SaveEvents command, CancellationToken cancellationToken)
    {
        var receivedOn = new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero);
        var sessions = (command.Sessions ?? []).Where(log => log is not null).Select(log => Normalize(log, receivedOn)).ToArray();
        var fines = (command.FeelFines ?? []).Where(fine => fine is not null).Select(fine => fine with { ReceivedOn = receivedOn }).ToArray();

        var messages = new List<IValidationMessage>();
        if (sessions.Length + fines.Length > SaveEvents.MaxEvents)
        {
            messages.Add(ValidationMessage.Error($"A batch holds at most {SaveEvents.MaxEvents} events, not {sessions.Length + fines.Length}."));
        }

        messages.AddRange(sessions.SelectMany(log => log.Validate().Messages));
        messages.AddRange(fines.SelectMany(fine => fine.Validate().Messages));
        var refused = Result.WithMessages(messages);
        if (!refused.IsValid)
        {
            logger.LogWarning("Events refused with {Errors} errors, the first: {FirstError}", refused.Errors.Count(), refused.Errors.First().Message);
            return Result.WithMessages<EventsReceipt>(messages);
        }

        var events = new TrainingEvents { Sessions = LastPerId(sessions, log => log.Id), FeelFines = LastPerId(fines, fine => fine.Id) };
        if (events.Sessions.Count + events.FeelFines.Count == 0)
        {
            return new EventsReceipt();
        }

        var saved = await store.SaveAsync(events, cancellationToken);
        if (!saved.IsValid)
        {
            return Result.WithMessages<EventsReceipt>(saved.Messages);
        }

        logger.LogInformation("Stored {Sessions} session logs and {FeelFines} feel-fine events", events.Sessions.Count, events.FeelFines.Count);

        // The events are stored: a plan that fails now is made again at the next model run.
        var plan = await makePlan.HandleAsync(MakePlan.AfterEvents, cancellationToken);
        if (!plan.IsValid)
        {
            logger.LogWarning("The plan after events was refused: {FirstError}", plan.Errors.First().Message);
        }

        return new EventsReceipt
        {
            Sessions = events.Sessions.Count,
            FeelFines = events.FeelFines.Count,
            PlanVersion = plan.IsValid ? plan.Value.Version : 0,
        };
    }

    /// <summary>Missing lists and a missing stop in the JSON become empty ones, so stored logs are whole; an older app sends no stretches.</summary>
    private static SessionLog Normalize(SessionLog log, DateTimeOffset receivedOn) => log with
    {
        Exercises = (log.Exercises ?? [])
            .Where(exercise => exercise is not null)
            .Select(exercise => exercise with { Sets = (exercise.Sets ?? []).Where(set => set is not null).ToArray() })
            .ToArray(),
        Stretches = (log.Stretches ?? []).Where(stretch => stretch is not null).ToArray(),
        Stop = log.Stop ?? SessionStop.None,
        ReceivedOn = receivedOn,
    };

    /// <summary>A batch may hold the same event twice (a resend queued twice): the last one counts.</summary>
    private static T[] LastPerId<T>(IEnumerable<T> items, Func<T, string> id)
        => items.GroupBy(id, StringComparer.Ordinal).Select(group => group.Last()).ToArray();
}
