namespace GemberFit.application.Commands;

/// <summary>Make today's plan again from the stored data, and store it when it changed (PLAN.md D40).</summary>
public sealed record MakePlan
{
    /// <summary>Asked for over the API: <c>GET /api/plan</c> without a plan, or a recompute.</summary>
    public static readonly MakePlan OnRequest = new MakePlan { Reason = "on request" };

    /// <summary>After the phone sent events.</summary>
    public static readonly MakePlan AfterEvents = new MakePlan { Reason = "after events" };

    /// <summary>After the hourly forecast (D55).</summary>
    public static readonly MakePlan AfterForecast = new MakePlan { Reason = "after the forecast" };

    /// <summary>Why the plan is made, for the log.</summary>
    public string Reason { get; init; } = string.Empty;
}
