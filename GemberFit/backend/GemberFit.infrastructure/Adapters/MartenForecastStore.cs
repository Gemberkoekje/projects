using Marten;

namespace GemberFit.infrastructure.Adapters;

/// <summary>Keeps the latest forecast in Marten: one document, replaced at every fetch.</summary>
public sealed class MartenForecastStore(IDocumentStore store) : IForecastStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<Forecast> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var forecast = await session.LoadAsync<Forecast>(Forecast.LatestId, cancellationToken);
        return forecast ?? Forecast.None;
    }

    /// <inheritdoc />
    public Task<Result> SaveAsync(Forecast forecast, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(forecast);

        return StoreAsync(forecast with { Id = Forecast.LatestId }, cancellationToken);
    }

    private async Task<Result> StoreAsync(Forecast forecast, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        session.Store(forecast);
        await session.SaveChangesAsync(cancellationToken);
        return Result.OK;
    }
}
