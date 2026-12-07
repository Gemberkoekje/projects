using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GemberFit.Api.Model;

/// <summary>
/// Runs the model on its own (PLAN.md D31): <see cref="ModelSchedule.Delay"/> after the last ingest
/// or profile change that stored something, and just after local midnight, when yesterday becomes
/// complete. Today's plan is made after each run (D40). A failed run is logged and the next one
/// tries again.
/// </summary>
public sealed class ModelRunner(
    ModelTrigger trigger,
    IServiceScopeFactory scopes,
    ModelSettings settings,
    ModelSchedule schedule,
    ILogger<ModelRunner> logger) : BackgroundService
{
    private readonly ModelTrigger trigger = trigger ?? throw new ArgumentNullException(nameof(trigger));
    private readonly IServiceScopeFactory scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly ModelSettings settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly ModelSchedule schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
    private readonly ILogger<ModelRunner> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var zone = settings.Zone();
        var nightly = AfterMidnight(Now(), zone);
        var pending = false;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var due = pending && trigger.LastRequest + schedule.Delay < nightly ? trigger.LastRequest + schedule.Delay : nightly;
                var wait = due - Now();
                if (await trigger.WaitAsync(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, stoppingToken))
                {
                    pending = true;
                    continue;
                }

                var now = Now();
                if (pending && now >= trigger.LastRequest + schedule.Delay)
                {
                    pending = false;
                    await RunAsync("after new data", stoppingToken);
                }

                if (now >= nightly)
                {
                    nightly = AfterMidnight(now, zone);
                    await RunAsync("after midnight", stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping.
        }
    }

    private static DateTimeOffset Now() => new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero);

    /// <summary>A minute past the next local midnight.</summary>
    private static DateTimeOffset AfterMidnight(DateTimeOffset now, TimeZoneInfo zone)
        => Minutes.StartOf(Minutes.DayOf(now, zone).AddDays(1), zone).AddMinutes(1);

    private async Task RunAsync(string reason, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<RecomputeMetricsHandler>();
            var result = await handler.HandleAsync(new RecomputeMetrics { Reason = reason }, cancellationToken);
            if (!result.IsValid)
            {
                logger.LogWarning("The model run {Reason} was refused: {FirstError}", reason, result.Errors.First().Message);
                return;
            }

            // Today's plan follows every model run (PLAN.md D40).
            var makePlan = scope.ServiceProvider.GetRequiredService<MakePlanHandler>();
            var plan = await makePlan.HandleAsync(new MakePlan { Reason = reason }, cancellationToken);
            if (!plan.IsValid)
            {
                logger.LogWarning("The plan {Reason} was refused: {FirstError}", reason, plan.Errors.First().Message);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The model run {Reason} failed", reason);
        }
    }
}
