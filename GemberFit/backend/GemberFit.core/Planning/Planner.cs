using GemberFit.core.Model;

namespace GemberFit.core.Planning;

/// <summary>
/// Makes today's plan (PLAN.md D33–D41, D45, D53–D58) from the stored data alone: the model's rows,
/// the session logs, "Ik voel me weer goed" and the forecast, at a given time. Pure, so the same data
/// gives the same plan.
/// </summary>
public static class Planner
{
    /// <summary>The version of the rules; it goes up when a plan would come out differently.</summary>
    public const int Version = 2;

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
        var strength = SessionSize.Strength(day);
        var walk = SessionSize.Walk(day);
        var outlooks = PlanWeeks.Outlooks(day, walk.Minutes);

        // D41 first: an unwell stop changes even a plan that is done.
        if (day.Unwell)
        {
            return Base(day, SessionSize.None, outlooks) with
            {
                Kind = PlanKind.Rest,
                Unwell = true,
                Week = PlanWeeks.Of(day, outlooks, PlanKind.Rest),
                Done = day.PlayedToday,
            };
        }

        // D40: after the day's first session the plan stays, unless it was the unwell rest. Only the
        // week follows, to tick today off.
        if (day.PlayedToday && current.Version > 0 && !current.Unwell)
        {
            return current with { Week = PlanWeeks.Of(day, outlooks, current.Kind), Done = true };
        }

        // D56: the week's layout picks today's kind; readiness and that kind's cap may make it rest.
        var outdoor = PlanWeeks.TodayIsWalk(day, outlooks);
        var size = outdoor ? walk : strength;
        var rest = size.CapUsedUp || day.Readiness < day.Settings.LightFrom;
        var kind = Kind(rest, outdoor);
        var walks = !rest && !walk.CapUsedUp;
        return Base(day, size, outlooks) with
        {
            Kind = kind,
            TargetMinutes = rest ? 0 : size.Minutes,
            Session = rest || strength.CapUsedUp ? PlannedSession.None : SessionBuilder.Proposal(day, strength.Minutes),
            Lighter = SessionBuilder.Lighter(day),
            Walk = walks ? WalkBuilder.Walk(day.Settings, walk.Minutes) : PlannedWalk.None,
            LighterWalk = walks ? WalkBuilder.Lighter(day.Settings) : PlannedWalk.None,
            Week = PlanWeeks.Of(day, outlooks, kind),
            Done = day.PlayedToday,
        };
    }

    private static PlanKind Kind(bool rest, bool outdoor)
    {
        if (rest)
        {
            return PlanKind.Rest;
        }

        return outdoor ? PlanKind.Outdoor : PlanKind.Indoor;
    }

    private static Plan Base(PlanDay day, SessionSize size, IReadOnlyList<DayOutlook> outlooks) => new Plan
    {
        Id = Plan.IdFor(day.Today),
        Date = day.Today,
        Readiness = day.Readiness,
        Headline = PlanReasons.Headline(day, size),
        Reasons = PlanReasons.For(day, size),
        Weather = outlooks[0].Line,
        PlannerVersion = Version,
    };
}
