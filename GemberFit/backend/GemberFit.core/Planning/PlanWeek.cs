namespace GemberFit.core.Planning;

/// <summary>The week on Vandaag (PLAN.md D56, D58): Monday to Sunday, and the strength sessions.</summary>
public sealed record PlanWeek
{
    /// <summary>No week: a plan made before slice 4.</summary>
    public static readonly PlanWeek None = new PlanWeek();

    /// <summary>The strength sessions a week the user asked for, a minimum (D56).</summary>
    public int StrengthTarget { get; init; }

    /// <summary>The days this week with an indoor session so far, today included: "kracht 1 van 3".</summary>
    public int StrengthDone { get; init; }

    /// <summary>Monday to Sunday.</summary>
    public IReadOnlyList<WeekDay> Days { get; init; } = [];
}
