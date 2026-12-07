namespace GemberFit.application.Queries;

/// <summary>Today's plan (PLAN.md D40).</summary>
public sealed record GetPlan : IQuery<Result<Plan>>
{
    /// <summary>The one query.</summary>
    public static readonly GetPlan Today = new GetPlan();
}
