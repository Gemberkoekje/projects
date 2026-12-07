namespace GemberFit.core.Model;

/// <summary>
/// Sleep per local day (PLAN.md D28). Awake means outside every sleep session. A night belongs to
/// the day it ends on; its sleep is the minutes of its asleep stages, or the whole session when it
/// has no stages. Overlapping sessions of two apps count each minute once.
/// </summary>
public sealed class SleepDays
{
    /// <summary>Health Connect's stage codes that count as asleep: sleeping, light, deep and REM.</summary>
    public static readonly IReadOnlySet<int> AsleepStages = new HashSet<int> { 2, 4, 5, 6 };

    private readonly HashSet<DateTimeOffset> inSession;
    private readonly Dictionary<DateOnly, List<SleepSession>> byDay;
    private readonly Dictionary<DateOnly, int> asleepMinutes;

    private SleepDays(HashSet<DateTimeOffset> inSession, Dictionary<DateOnly, List<SleepSession>> byDay, Dictionary<DateOnly, int> asleepMinutes)
    {
        this.inSession = inSession;
        this.byDay = byDay;
        this.asleepMinutes = asleepMinutes;
    }

    /// <summary>Reads the sessions.</summary>
    /// <param name="sessions">Sleep sessions of any app, in any order.</param>
    /// <param name="zone">The zone of the days.</param>
    /// <returns>Sleep per day.</returns>
    public static SleepDays Build(IEnumerable<SleepSession> sessions, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(zone);

        var inSession = new HashSet<DateTimeOffset>();
        var byDay = new Dictionary<DateOnly, List<SleepSession>>();
        foreach (var session in sessions.OrderBy(session => session.Start).ThenBy(session => session.Id, StringComparer.Ordinal))
        {
            inSession.UnionWith(Minutes.Between(session.Start, session.End));

            var day = Minutes.DayOf(session.End, zone);
            if (!byDay.TryGetValue(day, out var ofDay))
            {
                ofDay = [];
                byDay[day] = ofDay;
            }

            ofDay.Add(session);
        }

        var asleepMinutes = byDay.ToDictionary(pair => pair.Key, pair => pair.Value.SelectMany(AsleepMinutesOf).Distinct().Count());
        return new SleepDays(inSession, byDay, asleepMinutes);
    }

    /// <summary>The days that a session ends on, in order.</summary>
    public IEnumerable<DateOnly> Days => byDay.Keys.Order();

    /// <summary>The first day a session ends on; <see cref="DateOnly.MaxValue"/> when there is none.</summary>
    /// <returns>The date.</returns>
    public DateOnly FirstDay() => byDay.Count == 0 ? DateOnly.MaxValue : byDay.Keys.Min();

    /// <summary>Whether a minute is outside every sleep session.</summary>
    /// <param name="minute">The minute (see <see cref="Minutes.Of"/>).</param>
    /// <returns>True when awake.</returns>
    public bool IsAwake(DateTimeOffset minute) => !inSession.Contains(minute);

    /// <summary>The sessions that end on a day.</summary>
    /// <param name="day">The date.</param>
    /// <returns>The sessions, possibly none.</returns>
    public IReadOnlyList<SleepSession> EndingOn(DateOnly day) => byDay.TryGetValue(day, out var sessions) ? sessions : [];

    /// <summary>The minutes asleep in the sessions that end on a day.</summary>
    /// <param name="day">The date.</param>
    /// <returns>The minutes, 0 without a session.</returns>
    public int AsleepMinutes(DateOnly day) => asleepMinutes.TryGetValue(day, out var minutes) ? minutes : 0;

    private static IEnumerable<DateTimeOffset> AsleepMinutesOf(SleepSession session)
        => session.Stages.Count == 0
            ? Minutes.Between(session.Start, session.End)
            : session.Stages.Where(stage => AsleepStages.Contains(stage.Stage)).SelectMany(stage => Minutes.Between(stage.Start, stage.End));
}
