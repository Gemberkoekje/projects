namespace GemberFit.application.Commands;

/// <summary>
/// Fetches the forecast and keeps it as the latest (PLAN.md D55), then makes today's plan again (D40).
/// The plan is made after every fetch, changed forecast or not, because it follows the clock too: a
/// dry stretch that is over by now no longer fits the walk. It is only stored when it changed.
/// </summary>
public sealed class FetchForecastHandler(
    IForecastSource source,
    IForecastStore store,
    MakePlanHandler makePlan,
    ILogger<FetchForecastHandler> logger)
{
    private readonly IForecastSource source = source ?? throw new ArgumentNullException(nameof(source));
    private readonly IForecastStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly MakePlanHandler makePlan = makePlan ?? throw new ArgumentNullException(nameof(makePlan));
    private readonly ILogger<FetchForecastHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The forecast as stored, or why it could not be fetched or stored.</returns>
    public Task<Result<Forecast>> HandleAsync(FetchForecast command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return FetchAsync(command, cancellationToken);
    }

    private async Task<Result<Forecast>> FetchAsync(FetchForecast command, CancellationToken cancellationToken)
    {
        var fetched = await source.FetchAsync(cancellationToken);
        if (!fetched.IsValid)
        {
            logger.LogWarning("The forecast {Reason} could not be fetched: {FirstError}", command.Reason, fetched.Errors.First().Message);
            return fetched;
        }

        var forecast = fetched.Value;
        var before = await store.GetAsync(cancellationToken);
        var saved = await store.SaveAsync(forecast, cancellationToken);
        if (!saved.IsValid)
        {
            return Result.WithMessages<Forecast>(saved.Messages);
        }

        if (forecast.SameHoursAs(before))
        {
            logger.LogDebug("Forecast {Reason} unchanged, {Hours} hours", command.Reason, forecast.Hours.Count);
        }
        else
        {
            logger.LogInformation("Forecast {Reason} stored with {Hours} hours", command.Reason, forecast.Hours.Count);
        }

        var plan = await makePlan.HandleAsync(MakePlan.AfterForecast, cancellationToken);
        if (!plan.IsValid)
        {
            logger.LogWarning("The plan after the forecast was refused: {FirstError}", plan.Errors.First().Message);
        }

        return forecast;
    }
}
