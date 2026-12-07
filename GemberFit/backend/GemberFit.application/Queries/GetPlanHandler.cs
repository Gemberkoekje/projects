using GemberFit.application.Commands;

namespace GemberFit.application.Queries;

/// <summary>Answers <see cref="GetPlan"/>: the stored plan of today, or a new one when there is none yet.</summary>
public sealed class GetPlanHandler(IPlanStore plans, MakePlanHandler makePlan, ModelSettings model)
{
    private readonly IPlanStore plans = plans ?? throw new ArgumentNullException(nameof(plans));
    private readonly MakePlanHandler makePlan = makePlan ?? throw new ArgumentNullException(nameof(makePlan));
    private readonly ModelSettings model = model ?? throw new ArgumentNullException(nameof(model));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Today's plan, or why it could not be made.</returns>
    public Task<Result<Plan>> HandleAsync(GetPlan query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return GetAsync(cancellationToken);
    }

    private async Task<Result<Plan>> GetAsync(CancellationToken cancellationToken)
    {
        var today = Minutes.DayOf(new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero), model.Zone());
        var stored = await plans.GetAsync(today, cancellationToken);
        return stored.IsValid
            ? stored
            : await makePlan.HandleAsync(MakePlan.OnRequest, cancellationToken);
    }
}
