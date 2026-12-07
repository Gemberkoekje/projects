using System.Text.Json;
using System.Text.Json.Serialization;
using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.TestHelpers;

/// <summary>Made-up histories for the planner specs.</summary>
internal static class PlanFixtures
{
    public static readonly PlanSettings Numbers = new PlanSettings();

    public static readonly ExerciseLibrary Library = ExerciseLibrary.Default;

    /// <summary>Monday 7 December 2026.</summary>
    public static readonly DateOnly Monday = new DateOnly(2026, 12, 07);

    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Makes today's plan with the default library and numbers.</summary>
    public static Plan Make(PlanningHistory history, Plan stored) => Planner.Make(history, stored, Library, Numbers, Settings);

    /// <summary>Makes today's plan without a stored one.</summary>
    public static Plan Make(PlanningHistory history) => Make(history, Plan.None);

    /// <summary>
    /// The rows that give <paramref name="readiness"/> today (D37) without penalties: yesterday a
    /// buffer of 20 with the fatigue to match, last night 7.5 hours and a resting heart rate of 57.
    /// </summary>
    public static DailyMetrics[] Ready(DateOnly today, int readiness) =>
    [
        new DailyMetrics { Date = today.AddDays(-1), Buffer = 20, Fatigue = 20 - ((readiness - 60) / 4.0), Load = 10, CoverageHours = 15 },
        new DailyMetrics { Date = today, RestingHeartRate = 57, RestingBaseline = 57, SleepMinutes = 450 },
    ];

    /// <summary>A session played at 18:00 on a day.</summary>
    public static SessionLog Played(
        DateOnly day,
        int minutes,
        SessionVariant variant = SessionVariant.Proposal,
        SessionOutcome outcome = SessionOutcome.Completed,
        params ExerciseLog[] exercises) => new SessionLog
        {
            Id = $"{day:yyyyMMdd}-{variant}-{minutes}",
            PlanDate = day,
            PlanVersion = 1,
            Variant = variant,
            StartedAt = At(day, 18),
            EndedAt = At(day, 18).AddMinutes(minutes),
            PlannedMinutes = minutes,
            Outcome = outcome,
            Exercises = exercises,
        };

    /// <summary>A completed proposal of 20 minutes on each of <paramref name="days"/> days up to <paramref name="last"/>.</summary>
    public static IEnumerable<SessionLog> Daily(DateOnly last, int days, int minutes = 20)
        => Enumerable.Range(0, days).Select(back => Played(last.AddDays(-back), minutes));

    /// <summary>A completed walk on each of <paramref name="days"/> days up to <paramref name="last"/>.</summary>
    public static IEnumerable<SessionLog> Walks(DateOnly last, int days, int minutes)
        => Enumerable.Range(0, days).Select(back => Played(last.AddDays(-back), minutes, SessionVariant.Walk));

    /// <summary>An exercise played as planned: one set per done value.</summary>
    public static ExerciseLog Did(string exerciseId, int target, params int[] done) => new ExerciseLog
    {
        ExerciseId = exerciseId,
        Target = target,
        Sets = done.Select(value => new SetLog { ExerciseId = exerciseId, Target = target, Done = value }).ToArray(),
    };

    /// <summary>The default library with some ladders starting higher (the open question of D39).</summary>
    public static ExerciseLibrary StartingAt(params string[] ids)
    {
        var moved = Library.All.Where(exercise => ids.Contains(exercise.Id)).Select(exercise => exercise.Pattern).ToHashSet();
        var exercises = Library.All
            .Select(exercise => exercise with { Start = moved.Contains(exercise.Pattern) ? ids.Contains(exercise.Id) : exercise.Start })
            .ToArray();
        var library = ExerciseLibrary.Parse(JsonSerializer.Serialize(new { exercises }, Json));
        return library.Value;
    }
}
