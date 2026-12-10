namespace GemberFit.test.TestHelpers;

/// <summary>An <see cref="IForecastStore"/> in memory: the latest forecast only, as in Marten.</summary>
internal sealed class InMemoryForecastStore : IForecastStore
{
    private readonly object gate = new object();
    private Forecast latest = Forecast.None;

    /// <summary>How often <see cref="SaveAsync"/> ran.</summary>
    public int Saves { get; private set; }

    public Task<Forecast> GetAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            return Task.FromResult(latest);
        }
    }

    public Task<Result> SaveAsync(Forecast forecast, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            latest = forecast;
            Saves++;
        }

        return Task.FromResult(Result.OK);
    }
}

/// <summary>An <see cref="IForecastSource"/> that answers what it is told to.</summary>
internal sealed class FakeForecastSource : IForecastSource
{
    /// <summary>The next answer.</summary>
    public Result<Forecast> Answer { get; set; } = Result.WithMessages<Forecast>(ValidationMessage.Error("Nothing to answer yet."));

    public Task<Result<Forecast>> FetchAsync(CancellationToken cancellationToken = default) => Task.FromResult(Answer);
}
