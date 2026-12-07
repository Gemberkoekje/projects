namespace GemberFit.application.Ports;

/// <summary>Where the forecast for the user's home comes from (PLAN.md D55).</summary>
public interface IForecastSource
{
    /// <summary>Fetches the forecast for the coming days.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The forecast, stamped with the time of fetching, or why it could not be fetched.</returns>
    Task<Result<Forecast>> FetchAsync(CancellationToken cancellationToken = default);
}
