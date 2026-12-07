namespace GemberFit.application.Commands;

/// <summary>
/// Makes today's plan (PLAN.md D40) after a model run, after events, after the hourly forecast, and
/// when the phone asks before there is one. The plan depends only on the stored data (the profile's
/// equipment and strength target included, D46, D56; the forecast, D55) and the time, so a run over
/// unchanged data stores nothing.
/// </summary>
public sealed class MakePlanHandler(
    IPlanStore plans,
    IEventStore events,
    IDailyMetricsStore metrics,
    IProfileStore profiles,
    IForecastStore forecasts,
    ExerciseLibrary library,
    PlanSettings settings,
    ModelSettings model,
    ILogger<MakePlanHandler> logger)
{
    private readonly IPlanStore plans = plans ?? throw new ArgumentNullException(nameof(plans));
    private readonly IEventStore events = events ?? throw new ArgumentNullException(nameof(events));
    private readonly IDailyMetricsStore metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
    private readonly IProfileStore profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
    private readonly IForecastStore forecasts = forecasts ?? throw new ArgumentNullException(nameof(forecasts));
    private readonly ExerciseLibrary library = library ?? throw new ArgumentNullException(nameof(library));
    private readonly PlanSettings settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly ModelSettings model = model ?? throw new ArgumentNullException(nameof(model));
    private readonly ILogger<MakePlanHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Today's plan, or why it could not be stored.</returns>
    public Task<Result<Plan>> HandleAsync(MakePlan command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return MakeAsync(command, cancellationToken);
    }

    private async Task<Result<Plan>> MakeAsync(MakePlan command, CancellationToken cancellationToken)
    {
        var now = new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero);
        var today = Minutes.DayOf(now, model.Zone());

        // Today, yesterday, and the days yesterday's load is compared with (D40).
        var rows = await metrics.ListAsync(today.AddDays(-(settings.LoadDays + 1)), today, cancellationToken);
        var history = await events.HistoryAsync(cancellationToken);
        var profile = await profiles.GetAsync(cancellationToken);
        var forecast = await forecasts.GetAsync(cancellationToken);
        var stored = await plans.GetAsync(today, cancellationToken);
        var current = stored.IsValid ? stored.Value : Plan.None;

        var plan = Planner.Make(
            new PlanningHistory
            {
                Today = today,
                Now = now,
                Metrics = rows,
                Sessions = history.Sessions,
                FeelFines = history.FeelFines,
                Gear = Gear.Of(profile),
                StrengthPerWeek = profile == Profile.Empty ? Profile.DefaultStrengthPerWeek : profile.StrengthPerWeek,
                Forecast = forecast,
            },
            current,
            library,
            settings,
            model);
        if (ReferenceEquals(plan, current))
        {
            logger.LogDebug("Plan {Date} unchanged {Reason} at version {Version}", plan.Date, command.Reason, plan.Version);
            return plan;
        }

        var saved = await plans.SaveAsync(plan, cancellationToken);
        if (!saved.IsValid)
        {
            return Result.WithMessages<Plan>(saved.Messages);
        }

        logger.LogInformation(
            "Plan {Date} version {Version} made {Reason}: {Kind}, {Minutes} minutes, readiness {Readiness}, done {Done}",
            plan.Date,
            plan.Version,
            command.Reason,
            plan.Kind,
            plan.TargetMinutes,
            plan.Readiness,
            plan.Done);
        return plan;
    }
}
