using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GemberFit.Api.Weather;

/// <summary>
/// Fetches the forecast at the start and then every hour (PLAN.md D55); each fetch makes today's plan
/// again. Registered only when the home's coordinates are set. A failed fetch is logged, and the next
/// one tries again; after 6 hours without one the plan stays indoor.
/// </summary>
public sealed class ForecastRunner(IServiceScopeFactory scopes, ForecastSchedule schedule, ILogger<ForecastRunner> logger) : BackgroundService
{
    private readonly IServiceScopeFactory scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly ForecastSchedule schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
    private readonly ILogger<ForecastRunner> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(schedule.Interval);
        try
        {
            do
            {
                await FetchAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping.
        }
    }

    private async Task FetchAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<FetchForecastHandler>();
            await handler.HandleAsync(FetchForecast.Hourly, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The forecast fetch failed");
        }
    }
}
