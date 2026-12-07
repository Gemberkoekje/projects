namespace GemberFit.test.TestHelpers;

/// <summary>An <see cref="IDailyMetricsStore"/> in memory, with the Marten store's rules.</summary>
internal sealed class InMemoryDailyMetricsStore : IDailyMetricsStore
{
    private readonly object gate = new object();
    private DailyMetrics[] rows = [];

    public IReadOnlyList<DailyMetrics> Rows
    {
        get
        {
            lock (gate)
            {
                return rows;
            }
        }
    }

    /// <summary>How often <see cref="ReplaceAllAsync"/> ran.</summary>
    public int Replacements { get; private set; }

    public Task<Result> ReplaceAllAsync(IReadOnlyList<DailyMetrics> rows, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            this.rows = rows.OrderBy(row => row.Date).ToArray();
            Replacements++;
        }

        return Task.FromResult(Result.OK);
    }

    public Task<IReadOnlyList<DailyMetrics>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<DailyMetrics>>(Rows.Where(row => row.Date >= from && row.Date <= to).ToArray());

    public Task<Result<DailyMetrics>> LatestAsync(CancellationToken cancellationToken = default)
    {
        var current = Rows;
        Result<DailyMetrics> latest = current.Count == 0
            ? Result.WithMessages<DailyMetrics>(ValidationMessage.Error("The model has not run yet."))
            : current[^1];
        return Task.FromResult(latest);
    }
}

/// <summary>An <see cref="IProfileStore"/> in memory.</summary>
internal sealed class InMemoryProfileStore : IProfileStore
{
    public Profile Profile { get; private set; } = Profile.Empty;

    /// <summary>How often <see cref="SaveAsync"/> ran.</summary>
    public int Saves { get; private set; }

    public Task<Profile> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(Profile);

    public Task<Result> SaveAsync(Profile profile, CancellationToken cancellationToken = default)
    {
        Profile = profile;
        Saves++;
        return Task.FromResult(Result.OK);
    }
}
