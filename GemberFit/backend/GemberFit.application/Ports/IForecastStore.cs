namespace GemberFit.application.Ports;

/// <summary>Keeps the latest forecast (PLAN.md D55).</summary>
public interface IForecastStore
{
    /// <summary>The latest forecast.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The forecast, or <see cref="Forecast.None"/> when none was fetched yet.</returns>
    Task<Forecast> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores a forecast, replacing the one before.</summary>
    /// <param name="forecast">The forecast.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>OK, or why it could not be stored.</returns>
    Task<Result> SaveAsync(Forecast forecast, CancellationToken cancellationToken = default);
}
