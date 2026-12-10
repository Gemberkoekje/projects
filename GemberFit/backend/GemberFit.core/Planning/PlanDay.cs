using GemberFit.core.Model;
using GemberFit.core.Training;
using GemberFit.core.Weather;

namespace GemberFit.core.Planning;

/// <summary>What the parts of the planner share about the day being planned.</summary>
internal sealed class PlanDay
{
    /// <summary>Initializes a new instance of the <see cref="PlanDay"/> class.</summary>
    /// <param name="history">The stored data.</param>
    /// <param name="library">The exercise library.</param>
    /// <param name="settings">The planner's numbers.</param>
    /// <param name="model">The model's numbers: readiness and the time zone.</param>
    public PlanDay(PlanningHistory history, ExerciseLibrary library, PlanSettings settings, ModelSettings model)
    {
        Library = library;
        Gear = history.Gear ?? Gear.Nothing;
        Settings = settings;
        Model = model;
        Zone = model.Zone();
        Today = history.Today;
        Now = history.Now == default ? Minutes.StartOf(Today, Zone) : history.Now;
        StrengthPerWeek = Math.Clamp(history.StrengthPerWeek, 0, Profile.MaxStrengthPerWeek);

        // D55: an old forecast counts as none, so the plan stays indoor.
        var forecast = history.Forecast ?? Forecast.None;
        Forecast = (forecast.Hours ?? []).Count > 0 && Now - forecast.FetchedAt <= TimeSpan.FromHours(settings.ForecastMaxAgeHours)
            ? forecast
            : Forecast.None;

        var metrics = history.Metrics ?? [];
        HasToday = metrics.Any(row => row.Date == Today);
        HasYesterday = metrics.Any(row => row.Date == Today.AddDays(-1));
        TodayRow = metrics.FirstOrDefault(row => row.Date == Today) ?? new DailyMetrics { Date = Today };
        YesterdayRow = metrics.FirstOrDefault(row => row.Date == Today.AddDays(-1)) ?? new DailyMetrics { Date = Today.AddDays(-1) };
        Metrics = metrics;

        // Sessions after today (a phone clock ahead) don't exist yet for this plan.
        Sessions = (history.Sessions ?? []).Where(session => session.Day(Zone) <= Today).OrderBy(session => session.StartedAt).ToArray();
        PlayedToday = Sessions.Any(session => session.Day(Zone) == Today);

        // D41: the latest unwell stop counts until a later "Ik voel me weer goed".
        var lastFine = (history.FeelFines ?? []).Select(fine => fine.At).DefaultIfEmpty(DateTimeOffset.MinValue).Max();
        var open = Sessions.Where(session => session.Stop.Reason == StopReason.Unwell && session.EndedAt > lastFine).ToArray();
        Unwell = open.Length > 0;
        UnwellDay = Unwell ? open.Max(session => session.Day(Zone)) : default;

        // D37: yesterday's buffer and fatigue, with the night that ends today.
        var readiness = global::GemberFit.core.Model.Readiness.Of(
            YesterdayRow.Buffer,
            YesterdayRow.Fatigue,
            TodayRow.RestingHeartRate,
            TodayRow.RestingBaseline,
            TodayRow.SleepMinutes,
            model);
        Readiness = Unwell ? Math.Min(readiness, settings.UnwellReadiness) : readiness;
    }

    /// <summary>The exercise library.</summary>
    public ExerciseLibrary Library { get; }

    /// <summary>The user's equipment (D46).</summary>
    public Gear Gear { get; }

    /// <summary>The planner's numbers.</summary>
    public PlanSettings Settings { get; }

    /// <summary>The model's numbers.</summary>
    public ModelSettings Model { get; }

    /// <summary>The zone of the days.</summary>
    public TimeZoneInfo Zone { get; }

    /// <summary>The day being planned.</summary>
    public DateOnly Today { get; }

    /// <summary>When the plan is made.</summary>
    public DateTimeOffset Now { get; }

    /// <summary>The Monday of today's week.</summary>
    public DateOnly Monday => SessionSize.WeekOf(Today);

    /// <summary>The strength sessions a week the user asked for (D56).</summary>
    public int StrengthPerWeek { get; }

    /// <summary>The forecast, or <see cref="Forecast.None"/> when there is none younger than 6 hours (D55).</summary>
    public Forecast Forecast { get; }

    /// <summary>The model's rows.</summary>
    public IReadOnlyList<DailyMetrics> Metrics { get; }

    /// <summary>True when the model has a row for today.</summary>
    public bool HasToday { get; }

    /// <summary>True when the model has a row for yesterday.</summary>
    public bool HasYesterday { get; }

    /// <summary>Today's row, or an empty one.</summary>
    public DailyMetrics TodayRow { get; }

    /// <summary>Yesterday's row, or an empty one.</summary>
    public DailyMetrics YesterdayRow { get; }

    /// <summary>The session logs up to today, oldest first.</summary>
    public IReadOnlyList<SessionLog> Sessions { get; }

    /// <summary>True once a session was played today.</summary>
    public bool PlayedToday { get; }

    /// <summary>True from an unwell stop until "Ik voel me weer goed" (D41).</summary>
    public bool Unwell { get; }

    /// <summary>The day of the unwell stop, while <see cref="Unwell"/>.</summary>
    public DateOnly UnwellDay { get; }

    /// <summary>Today's readiness (D37), capped while unwell (D41).</summary>
    public int Readiness { get; }

    /// <summary>The days this week up to a day with an indoor session, finished or not (D56).</summary>
    /// <param name="through">The last day counted.</param>
    /// <returns>The number of days.</returns>
    public int StrengthDays(DateOnly through)
        => Sessions.Where(session => !session.Variant.IsWalk()).Select(session => session.Day(Zone)).Where(day => day >= Monday && day <= through).Distinct().Count();

    /// <summary>The sessions logged on a day.</summary>
    /// <param name="day">The local day.</param>
    /// <returns>The sessions, oldest first.</returns>
    public IEnumerable<SessionLog> On(DateOnly day) => Sessions.Where(session => session.Day(Zone) == day);

    /// <summary>Whether a set of an exercise was played on a day, in any session.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <param name="day">The local day.</param>
    /// <returns>True when it was.</returns>
    public bool PlayedOn(string exerciseId, DateOnly day)
        => Sessions.Any(session => session.Day(Zone) == day
            && session.Exercises.Any(exercise => exercise.Sets.Any(set => set.ExerciseId == exerciseId)));
}
