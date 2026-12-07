using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>The forecast for the rest of the week, its layout (PLAN.md D56) and the week on Vandaag (D58).</summary>
internal static class PlanWeeks
{
    /// <summary>Today to Sunday, as the forecast sees them.</summary>
    /// <param name="day">The day.</param>
    /// <param name="walkMinutes">Today's walk: the length a dry stretch must have.</param>
    /// <returns>One outlook per day, today first.</returns>
    public static DayOutlook[] Outlooks(PlanDay day, int walkMinutes)
    {
        var days = day.Monday.AddDays(6).DayNumber - day.Today.DayNumber + 1;
        return Enumerable.Range(0, days)
            .Select(offset => DayOutlook.Of(day.Today.AddDays(offset), day.Forecast, day.Now, walkMinutes, day.Zone, day.Settings))
            .ToArray();
    }

    /// <summary>Whether today is a walk in the layout of today to Sunday (D56).</summary>
    /// <param name="day">The day.</param>
    /// <param name="outlooks">Today to Sunday.</param>
    /// <returns>True for a walk, false for strength.</returns>
    public static bool TodayIsWalk(PlanDay day, IReadOnlyList<DayOutlook> outlooks)
        => !WeekLayout.Lay(outlooks.Select(outlook => outlook.Walkable).ToArray(), StrengthLeft(day, day.Today.AddDays(-1)))[0];

    /// <summary>The week on Vandaag.</summary>
    /// <param name="day">The day.</param>
    /// <param name="outlooks">Today to Sunday.</param>
    /// <param name="today">Today's kind in the plan.</param>
    /// <returns>Monday to Sunday.</returns>
    public static PlanWeek Of(PlanDay day, IReadOnlyList<DayOutlook> outlooks, PlanKind today)
    {
        // A day that was played, or is a rest day, holds no session from the layout: it starts tomorrow.
        var open = !day.PlayedToday && (today is PlanKind.Indoor or PlanKind.Outdoor);
        var skip = open ? 0 : 1;
        var layout = WeekLayout.Lay(
            outlooks.Skip(skip).Select(outlook => outlook.Walkable).ToArray(),
            StrengthLeft(day, open ? day.Today.AddDays(-1) : day.Today));

        var days = Enumerable.Range(0, 7).Select(offset =>
        {
            var date = day.Monday.AddDays(offset);
            var played = day.On(date).ToArray();
            if (date < day.Today)
            {
                return new WeekDay { Date = date, Kind = Played(played), Done = played.Length > 0 };
            }

            var index = date.DayNumber - day.Today.DayNumber;
            return new WeekDay
            {
                Date = date,
                Kind = played.Length > 0 ? Played(played) : Expected(today, index == 0, index - skip, layout),
                Done = played.Length > 0,
                Weather = outlooks[index].Weather,
            };
        });
        return new PlanWeek { StrengthTarget = day.StrengthPerWeek, StrengthDone = day.StrengthDays(day.Today), Days = days.ToArray() };
    }

    private static int StrengthLeft(PlanDay day, DateOnly through) => Math.Max(0, day.StrengthPerWeek - day.StrengthDays(through));

    /// <summary>Strength when any session of the day was indoors.</summary>
    private static WeekDayKind Played(SessionLog[] played)
    {
        if (played.Any(session => !session.Variant.IsWalk()))
        {
            return WeekDayKind.Strength;
        }

        return played.Length > 0 ? WeekDayKind.Walk : WeekDayKind.None;
    }

    private static WeekDayKind Expected(PlanKind today, bool isToday, int index, bool[] layout)
    {
        if (isToday)
        {
            return today switch
            {
                PlanKind.Outdoor => WeekDayKind.Walk,
                PlanKind.Indoor => WeekDayKind.Strength,
                _ => WeekDayKind.Rest,
            };
        }

        return layout[index] ? WeekDayKind.Strength : WeekDayKind.Walk;
    }
}
