namespace GemberFit.Api.Endpoints;

/// <summary><c>GET /api/plan</c>: today's plan (PLAN.md D40), made first when there is none yet.</summary>
public static class PlanEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/plan";

    /// <summary>Handles the request.</summary>
    /// <param name="handler">The query handler.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with the plan, or 400 when it could not be stored.</returns>
    public static async Task<IResult> HandleAsync(GetPlanHandler handler, CancellationToken cancellationToken)
    {
        var plan = await handler.HandleAsync(GetPlan.Today, cancellationToken);
        return plan.IsValid
            ? Results.Ok(plan.Value)
            : Problems.From(plan.Messages);
    }
}
