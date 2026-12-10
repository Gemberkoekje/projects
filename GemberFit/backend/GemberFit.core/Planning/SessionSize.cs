using GemberFit.core.Model;
using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>
/// How long today's indoor session or walk is (PLAN.md D34–D36, D54), and what held it back. Each kind
/// has its own baseline and week cap; a break shrinks both.
/// </summary>
internal sealed record SessionSize
{
    /// <summary>Nothing worked out: an unwell day.</summary>
    public static readonly SessionSize None = new SessionSize();

    /// <summary>The minutes, before laying the session out.</summary>
    public int Minutes { get; init; }

    /// <summary>The days since the last completed session when the baseline shrank (D35); otherwise 0.</summary>
    public int BreakDays { get; init; }

    /// <summary>This week's cap in minutes; 0 when there is none (D35).</summary>
    public int WeekCap { get; init; }

    /// <summary>The minutes done this week so far.</summary>
    public int WeekDone { get; init; }

    /// <summary>True when the cap leaves less than the shortest session (D35).</summary>
    public bool CapUsedUp { get; init; }

    /// <summary>True when the cap made the session shorter.</summary>
    public bool CapTrimmed { get; init; }

    /// <summary>Works out today's indoor session (D34–D36).</summary>
    /// <param name="day">The day.</param>
    /// <returns>The minutes and what held them back.</returns>
    public static SessionSize Strength(PlanDay day) => For(day, Kind.OfStrength(day.Settings));

    /// <summary>Works out today's walk (D54).</summary>
    /// <param name="day">The day.</param>
    /// <returns>The minutes and what held them back.</returns>
    public static SessionSize Walk(PlanDay day) => For(day, Kind.OfWalk(day.Settings));

    private static SessionSize For(PlanDay day, Kind kind)
    {
        var size = Baseline(day, kind);
        var cap = WeekCapOf(day, kind);
        if (cap == 0)
        {
            return size;
        }

        var done = day.Sessions
            .Where(session => session.Variant.IsWalk() == kind.IsWalk && WeekOf(session.Day(day.Zone)) == WeekOf(day.Today))
            .Sum(session => session.MinutesDone());
        var left = cap - done;
        return size with
        {
            WeekCap = cap,
            WeekDone = done,
            CapUsedUp = left < kind.Min,
            CapTrimmed = left >= kind.Min && left < size.Minutes,
            Minutes = left >= kind.Min ? Math.Min(size.Minutes, left) : size.Minutes,
        };
    }

    /// <summary>
    /// D34–D36, D54: the median of the kind's last completed sessions, shrunk after a break, times the
    /// band's factor. The first indoor session is 10 minutes flat; walks start from a baseline of 20.
    /// </summary>
    private static SessionSize Baseline(PlanDay day, Kind kind)
    {
        var settings = day.Settings;
        var completed = day.Sessions.Where(session => session.Completed).ToArray();
        var own = completed
            .Where(session => session.Variant == kind.Variant)
            .OrderByDescending(session => session.StartedAt)
            .Take(settings.BaselineSessions)
            .Select(session => (double)session.PlannedMinutes)
            .ToArray();
        if (own.Length == 0 && !kind.IsWalk)
        {
            return new SessionSize { Minutes = settings.FirstMinutes };
        }

        // A break is days without any completed session, indoor or outdoor (D54).
        var gap = completed.Length == 0 ? 0 : day.Today.DayNumber - completed.Max(session => session.Day(day.Zone)).DayNumber;
        var shrinkDays = Math.Max(0, gap - settings.BreakGraceDays);
        var shrink = Math.Min(1, shrinkDays * settings.BreakShrinkPerDay);
        var start = own.Length == 0 ? kind.First : Stats.Median(own);
        var baseline = Math.Max(kind.Min, start * (1 - shrink));
        var minutes = (int)Math.Round(baseline * Factor(day.Readiness, settings), MidpointRounding.AwayFromZero);
        return new SessionSize
        {
            Minutes = Math.Clamp(minutes, kind.Min, kind.Max),
            BreakDays = shrinkDays > 0 ? gap : 0,
        };
    }

    /// <summary>D35, D54: 110% of the kind's minutes in the last week that had any, plus 10 minutes; 0 without such a week.</summary>
    private static int WeekCapOf(PlanDay day, Kind kind)
    {
        var thisWeek = WeekOf(day.Today);
        var last = day.Sessions
            .Where(session => session.Variant.IsWalk() == kind.IsWalk && session.Day(day.Zone) < thisWeek)
            .GroupBy(session => WeekOf(session.Day(day.Zone)))
            .Select(week => new { Start = week.Key, Minutes = week.Sum(session => session.MinutesDone()) })
            .Where(week => week.Minutes > 0)
            .OrderByDescending(week => week.Start)
            .Select(week => week.Minutes)
            .FirstOrDefault();
        return last == 0
            ? 0
            : (int)Math.Round((last * day.Settings.WeekCapFactor) + day.Settings.WeekCapExtraMinutes, MidpointRounding.AwayFromZero);
    }

    private static double Factor(int readiness, PlanSettings settings)
    {
        if (readiness >= settings.MoreFrom)
        {
            return settings.MoreFactor;
        }

        return readiness >= settings.NormalFrom ? settings.NormalFactor : settings.LightFactor;
    }

    /// <summary>The Monday a day's week starts on.</summary>
    /// <param name="day">The day.</param>
    /// <returns>That Monday.</returns>
    public static DateOnly WeekOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>What sets the two kinds apart: the variant of the baseline and the numbers.</summary>
    private sealed record Kind(bool IsWalk, SessionVariant Variant, int First, int Min, int Max)
    {
        public static Kind OfStrength(PlanSettings settings)
            => new Kind(IsWalk: false, SessionVariant.Proposal, settings.FirstMinutes, settings.MinMinutes, settings.MaxMinutes);

        public static Kind OfWalk(PlanSettings settings)
            => new Kind(IsWalk: true, SessionVariant.Walk, settings.WalkFirstMinutes, settings.WalkMinMinutes, settings.WalkMaxMinutes);
    }
}
