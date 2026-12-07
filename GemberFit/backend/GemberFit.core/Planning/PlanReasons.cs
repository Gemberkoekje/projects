using GemberFit.core.Model;

namespace GemberFit.core.Planning;

/// <summary>
/// The headline and the reasons on Vandaag (PLAN.md D40): fixed Dutch texts until Claude writes
/// them in slice 6. At most four reasons, in this order: the unwell stop, the week cap, a break,
/// yesterday's load, the resting heart rate, the night's sleep, yesterday's band coverage.
/// </summary>
internal static class PlanReasons
{
    /// <summary>The most reasons a plan shows.</summary>
    public const int Max = 4;

    private static readonly string[] Months =
        ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];

    /// <summary>The headline.</summary>
    /// <param name="day">The day.</param>
    /// <param name="size">The proposal's size.</param>
    /// <returns>A fixed text per readiness band; "Rustdag" when the week cap is used up.</returns>
    public static string Headline(PlanDay day, SessionSize size)
    {
        var settings = day.Settings;
        if (day.Unwell)
        {
            return "Rust tot het weer gaat";
        }

        if (size.CapUsedUp || day.Readiness < settings.LightFrom)
        {
            return "Rustdag";
        }

        if (day.Readiness >= settings.MoreFrom)
        {
            return "Je mag iets meer doen";
        }

        return day.Readiness >= settings.NormalFrom ? "Gewone training" : "Rustig aan vandaag";
    }

    /// <summary>The reasons.</summary>
    /// <param name="day">The day.</param>
    /// <param name="size">The proposal's size.</param>
    /// <returns>At most <see cref="Max"/>, most important first.</returns>
    public static IReadOnlyList<PlanReason> For(PlanDay day, SessionSize size)
        => Plan(day, size).Concat(Data(day)).Take(Max).ToArray();

    /// <summary>What changes the plan itself: the unwell stop, the week cap, a break.</summary>
    private static IEnumerable<PlanReason> Plan(PlanDay day, SessionSize size)
    {
        if (day.Unwell)
        {
            yield return Lowers($"{When(day.UnwellDay, day.Today)} gestopt: duizelig of onwel");
        }

        if (size.CapUsedUp)
        {
            yield return Lowers($"Weekgrens bereikt: {size.WeekDone} van {size.WeekCap} minuten");
        }
        else if (size.CapTrimmed)
        {
            yield return Lowers($"Weekgrens: nog {size.WeekCap - size.WeekDone} minuten deze week");
        }

        if (size.BreakDays > 0)
        {
            yield return Lowers($"{size.BreakDays} dagen geen training: iets korter");
        }
    }

    /// <summary>What the band says: load, resting heart rate, sleep, coverage.</summary>
    private static IEnumerable<PlanReason> Data(PlanDay day)
    {
        if (!day.HasToday && !day.HasYesterday)
        {
            yield return Note("Nog geen gegevens van het bandje");
            yield break;
        }

        if (day.HasYesterday && Load(day) is { } load)
        {
            yield return load;
        }

        yield return Resting(day);
        yield return Sleep(day);
        if (day.HasYesterday)
        {
            yield return Coverage(day);
        }
    }

    /// <summary>Yesterday's load against the median of the 14 days before it; nothing without those days.</summary>
    private static PlanReason Load(PlanDay day)
    {
        var settings = day.Settings;
        var yesterday = day.YesterdayRow;
        var before = day.Metrics
            .Where(row => row.Date < yesterday.Date && row.Date >= yesterday.Date.AddDays(-settings.LoadDays))
            .Select(row => row.Load)
            .ToArray();
        if (before.Length == 0 || Stats.Median(before) <= 0)
        {
            return null;
        }

        var ratio = yesterday.Load / Stats.Median(before);
        if (ratio >= settings.MuchHeavierRatio)
        {
            return Lowers("Gisteren veel zwaarder belast dan normaal");
        }

        if (ratio >= settings.HeavierRatio)
        {
            return Lowers("Gisteren zwaarder belast dan normaal");
        }

        return ratio < settings.LighterRatio ? Normal("Gisteren lichter belast dan normaal") : Normal("Gisteren normaal belast");
    }

    private static PlanReason Resting(PlanDay day)
    {
        var row = day.TodayRow;
        if (row.RestingHeartRate <= 0)
        {
            return Note("Nog geen rusthartslag van vannacht");
        }

        var resting = Whole(row.RestingHeartRate);
        var raised = row.RestingHeartRate - row.RestingBaseline;
        return raised >= day.Model.RestingRaisedBpm
            ? Lowers($"Rusthartslag {resting}, {Whole(raised)} hoger dan normaal")
            : Normal($"Rusthartslag {resting}, normaal voor jou");
    }

    private static PlanReason Sleep(PlanDay day)
    {
        var minutes = day.TodayRow.SleepMinutes;
        if (minutes <= 0)
        {
            return Note("Nog geen slaap van vannacht");
        }

        var text = string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} uur {minutes % 60:00}");
        return minutes < day.Model.ShortSleepHours * 60
            ? Lowers($"Korte nacht: {text}")
            : Normal($"{text} geslapen");
    }

    private static PlanReason Coverage(PlanDay day)
    {
        var hours = day.YesterdayRow.CoverageHours;
        return hours < day.Model.LowCoverageHours
            ? Note($"Bandje gisteren maar {Whole(hours)} uur gedragen")
            : Note($"Bandje gisteren {Whole(hours)} uur gedragen");
    }

    /// <summary>"Vandaag", "Gisteren", or "Op 3 december".</summary>
    private static string When(DateOnly day, DateOnly today)
    {
        if (day == today)
        {
            return "Vandaag";
        }

        return day == today.AddDays(-1) ? "Gisteren" : $"Op {day.Day} {Months[day.Month - 1]}";
    }

    private static int Whole(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static PlanReason Lowers(string text) => new PlanReason { Tone = ReasonTone.Lowers, Text = text };

    private static PlanReason Normal(string text) => new PlanReason { Tone = ReasonTone.Normal, Text = text };

    private static PlanReason Note(string text) => new PlanReason { Tone = ReasonTone.Note, Text = text };
}
