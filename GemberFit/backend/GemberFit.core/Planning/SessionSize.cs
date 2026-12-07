using GemberFit.core.Model;
using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>How long today's proposal is (PLAN.md D34–D36), and what held it back.</summary>
internal sealed record SessionSize
{
    /// <summary>Nothing worked out: an unwell day.</summary>
    public static readonly SessionSize None = new SessionSize();

    /// <summary>The proposal's minutes, before laying it out.</summary>
    public int Minutes { get; init; }

    /// <summary>The days since the last completed session when the baseline shrank (D35); otherwise 0.</summary>
    public int BreakDays { get; init; }

    /// <summary>This week's cap in minutes; 0 when there is none (D35).</summary>
    public int WeekCap { get; init; }

    /// <summary>The minutes done this week so far.</summary>
    public int WeekDone { get; init; }

    /// <summary>True when the cap leaves less than the shortest session: a rest day (D35).</summary>
    public bool CapUsedUp { get; init; }

    /// <summary>True when the cap made the proposal shorter.</summary>
    public bool CapTrimmed { get; init; }

    /// <summary>Works out today's size.</summary>
    /// <param name="day">The day.</param>
    /// <returns>The minutes and what held them back.</returns>
    public static SessionSize For(PlanDay day)
    {
        var size = Baseline(day);
        var cap = WeekCapOf(day);
        if (cap == 0)
        {
            return size;
        }

        var done = day.Sessions.Where(session => WeekOf(session.Day(day.Zone)) == WeekOf(day.Today)).Sum(session => session.MinutesDone());
        var left = cap - done;
        return size with
        {
            WeekCap = cap,
            WeekDone = done,
            CapUsedUp = left < day.Settings.MinMinutes,
            CapTrimmed = left >= day.Settings.MinMinutes && left < size.Minutes,
            Minutes = left >= day.Settings.MinMinutes ? Math.Min(size.Minutes, left) : size.Minutes,
        };
    }

    /// <summary>D34–D36: the median of the last completed proposals, shrunk after a break, times the band's factor.</summary>
    private static SessionSize Baseline(PlanDay day)
    {
        var settings = day.Settings;
        var completed = day.Sessions.Where(session => session.Completed).ToArray();
        var proposals = completed
            .Where(session => session.Variant == SessionVariant.Proposal)
            .OrderByDescending(session => session.StartedAt)
            .Take(settings.BaselineSessions)
            .Select(session => (double)session.PlannedMinutes)
            .ToArray();
        if (proposals.Length == 0)
        {
            return new SessionSize { Minutes = settings.FirstMinutes };
        }

        var gap = day.Today.DayNumber - completed.Max(session => session.Day(day.Zone)).DayNumber;
        var shrinkDays = Math.Max(0, gap - settings.BreakGraceDays);
        var shrink = Math.Min(1, shrinkDays * settings.BreakShrinkPerDay);
        var baseline = Math.Max(settings.MinMinutes, Stats.Median(proposals) * (1 - shrink));
        var minutes = (int)Math.Round(baseline * Factor(day.Readiness, settings), MidpointRounding.AwayFromZero);
        return new SessionSize
        {
            Minutes = Math.Clamp(minutes, settings.MinMinutes, settings.MaxMinutes),
            BreakDays = shrinkDays > 0 ? gap : 0,
        };
    }

    /// <summary>D35: 110% of the last week that had sessions, plus 10 minutes; 0 without such a week.</summary>
    private static int WeekCapOf(PlanDay day)
    {
        var thisWeek = WeekOf(day.Today);
        var last = day.Sessions
            .Where(session => session.Day(day.Zone) < thisWeek)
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
    private static DateOnly WeekOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
