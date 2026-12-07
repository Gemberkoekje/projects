namespace GemberFit.test.TestHelpers;

/// <summary>An <see cref="IPlanStore"/> in memory, with the Marten store's rules.</summary>
internal sealed class InMemoryPlanStore : IPlanStore
{
    private readonly object gate = new object();
    private readonly Dictionary<string, Plan> plans = new Dictionary<string, Plan>(StringComparer.Ordinal);

    /// <summary>How often <see cref="SaveAsync"/> ran.</summary>
    public int Saves { get; private set; }

    public Task<Result<Plan>> GetAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            Result<Plan> plan = plans.TryGetValue(Plan.IdFor(date), out var found)
                ? found
                : Result.WithMessages<Plan>(ValidationMessage.Error($"There is no plan for {Plan.IdFor(date)} yet."));
            return Task.FromResult(plan);
        }
    }

    public Task<Result> SaveAsync(Plan plan, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            plans[plan.Id] = plan;
            Saves++;
        }

        return Task.FromResult(Result.OK);
    }
}

/// <summary>An <see cref="IEventStore"/> in memory: one event per id, as in Marten.</summary>
internal sealed class InMemoryEventStore : IEventStore
{
    private readonly object gate = new object();
    private readonly Dictionary<string, SessionLog> sessions = new Dictionary<string, SessionLog>(StringComparer.Ordinal);
    private readonly Dictionary<string, FeelFine> fines = new Dictionary<string, FeelFine>(StringComparer.Ordinal);

    /// <summary>How often <see cref="SaveAsync"/> ran.</summary>
    public int Saves { get; private set; }

    public TrainingEvents Events
    {
        get
        {
            lock (gate)
            {
                return new TrainingEvents
                {
                    Sessions = sessions.Values.OrderBy(log => log.StartedAt).ToArray(),
                    FeelFines = fines.Values.OrderBy(fine => fine.At).ToArray(),
                };
            }
        }
    }

    public Task<Result> SaveAsync(TrainingEvents events, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            foreach (var log in events.Sessions)
            {
                sessions[log.Id] = log;
            }

            foreach (var fine in events.FeelFines)
            {
                fines[fine.Id] = fine;
            }

            Saves++;
        }

        return Task.FromResult(Result.OK);
    }

    public Task<TrainingEvents> HistoryAsync(CancellationToken cancellationToken = default) => Task.FromResult(Events);
}
