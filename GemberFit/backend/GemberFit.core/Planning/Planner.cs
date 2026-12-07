using GemberFit.core.Model;

namespace GemberFit.core.Planning;

/// <summary>
/// Makes today's plan (PLAN.md D33–D41, D45) from the stored data alone: the model's rows, the
/// session logs and "Ik voel me weer goed". Pure, so the same data gives the same plan.
/// </summary>
public static class Planner
{
    /// <summary>The version of the rules; it goes up when a plan would come out differently.</summary>
    public const int Version = 1;

    /// <summary>Makes today's plan.</summary>
    /// <param name="history">The stored data, with today's date.</param>
    /// <param name="stored">Today's stored plan, or <see cref="Plan.None"/>.</param>
    /// <param name="library">The exercise library.</param>
    /// <param name="settings">The planner's numbers.</param>
    /// <param name="model">The model's numbers, for readiness and the time zone.</param>
    /// <returns>
    /// The plan: <paramref name="stored"/> itself when nothing changed, otherwise the new plan with
    /// the next version. Once a session was played today it stays as it was, marked done (D40).
    /// </returns>
    public static Plan Make(PlanningHistory history, Plan stored, ExerciseLibrary library, PlanSettings settings, ModelSettings model)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(model);

        var day = new PlanDay(history, library, settings, model);
        var current = stored.Version > 0 && stored.Date == day.Today ? stored : Plan.None;
        var fresh = Fresh(day, current);
        if (current.Version == 0)
        {
            return fresh with { Version = 1 };
        }

        return current.SameContentAs(fresh) ? current : fresh with { Version = current.Version + 1 };
    }

    private static Plan Fresh(PlanDay day, Plan current)
    {
        // D41 first: an unwell stop changes even a plan that is done.
        if (day.Unwell)
        {
            return Base(day, SessionSize.None) with { Kind = PlanKind.Rest, Unwell = true, Done = day.PlayedToday };
        }

        // D40: after the day's first session the plan stays, unless it was the unwell rest.
        if (day.PlayedToday && current.Version > 0 && !current.Unwell)
        {
            return current with { Done = true };
        }

        var size = SessionSize.For(day);
        var rest = size.CapUsedUp || day.Readiness < day.Settings.LightFrom;
        return Base(day, size) with
        {
            Kind = rest ? PlanKind.Rest : PlanKind.Indoor,
            TargetMinutes = rest ? 0 : size.Minutes,
            Session = rest ? PlannedSession.None : SessionBuilder.Proposal(day, size.Minutes),
            Lighter = SessionBuilder.Lighter(day),
            Done = day.PlayedToday,
        };
    }

    private static Plan Base(PlanDay day, SessionSize size) => new Plan
    {
        Id = Plan.IdFor(day.Today),
        Date = day.Today,
        Readiness = day.Readiness,
        Headline = PlanReasons.Headline(day, size),
        Reasons = PlanReasons.For(day, size),
        PlannerVersion = Version,
    };
}
