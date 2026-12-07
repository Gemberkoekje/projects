namespace GemberFit.Api.Endpoints;

/// <summary>
/// <c>POST /api/metrics/recompute</c>: runs the model now and answers with the number of days and a
/// fingerprint of every row (PLAN.md D31). Two calls over the same data give the same fingerprint.
/// Today's plan is made again afterwards, as after every model run (D40).
/// </summary>
public static class RecomputeEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/metrics/recompute";

    /// <summary>Handles the request.</summary>
    /// <param name="handler">The command handler.</param>
    /// <param name="makePlan">Makes today's plan after the run.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with the receipt, or 400 when the rows or the plan could not be stored.</returns>
    public static async Task<IResult> HandleAsync(RecomputeMetricsHandler handler, MakePlanHandler makePlan, CancellationToken cancellationToken)
    {
        var receipt = await handler.HandleAsync(RecomputeMetrics.OnRequest, cancellationToken);
        if (!receipt.IsValid)
        {
            return Problems.From(receipt.Messages);
        }

        var plan = await makePlan.HandleAsync(MakePlan.OnRequest, cancellationToken);
        return plan.IsValid
            ? Results.Ok(receipt.Value)
            : Problems.From(plan.Messages);
    }
}
