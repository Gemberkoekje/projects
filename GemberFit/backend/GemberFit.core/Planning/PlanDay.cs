using GemberFit.core.Model;
using GemberFit.core.Training;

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

    /// <summary>Whether a set of an exercise was played on a day, in any session.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <param name="day">The local day.</param>
    /// <returns>True when it was.</returns>
    public bool PlayedOn(string exerciseId, DateOnly day)
        => Sessions.Any(session => session.Day(Zone) == day
            && session.Exercises.Any(exercise => exercise.Sets.Any(set => set.ExerciseId == exerciseId)));
}
