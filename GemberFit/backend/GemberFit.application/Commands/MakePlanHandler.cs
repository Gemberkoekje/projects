namespace GemberFit.application.Commands;

/// <summary>
/// Makes today's plan (PLAN.md D40) after a model run, after events, and when the phone asks before
/// there is one. The plan depends only on the stored data (the profile's equipment included, D46) and
/// today's date, so a run over unchanged data stores nothing.
/// </summary>
public sealed class MakePlanHandler(
    IPlanStore plans,
    IEventStore events,
    IDailyMetricsStore metrics,
    IProfileStore profiles,
    ExerciseLibrary library,
    PlanSettings settings,
    ModelSettings model,
    ILogger<MakePlanHandler> logger)
{
    private readonly IPlanStore plans = plans ?? throw new ArgumentNullException(nameof(plans));
    private readonly IEventStore events = events ?? throw new ArgumentNullException(nameof(events));
    private readonly IDailyMetricsStore metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
    private readonly IProfileStore profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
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
        var today = Minutes.DayOf(new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero), model.Zone());

        // Today, yesterday, and the days yesterday's load is compared with (D40).
        var rows = await metrics.ListAsync(today.AddDays(-(settings.LoadDays + 1)), today, cancellationToken);
        var history = await events.HistoryAsync(cancellationToken);
        var profile = await profiles.GetAsync(cancellationToken);
        var stored = await plans.GetAsync(today, cancellationToken);
        var current = stored.IsValid ? stored.Value : Plan.None;

        var plan = Planner.Make(
            new PlanningHistory
            {
                Today = today,
                Metrics = rows,
                Sessions = history.Sessions,
                FeelFines = history.FeelFines,
                Gear = Gear.Of(profile),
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
            plan.Session.Minutes,
            plan.Readiness,
            plan.Done);
        return plan;
    }
}
