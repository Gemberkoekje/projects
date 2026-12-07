namespace GemberFit.test.TestHelpers;

/// <summary>Heart rate, sleep and steps for the model specs, on the clock of Europe/Amsterdam.</summary>
internal static class ModelFixtures
{
    public static readonly ModelSettings Settings = new ModelSettings();

    public static readonly TimeZoneInfo Zone = Settings.Zone();

    /// <summary>Saturday 5 December 2026, the day of the two walks.</summary>
    public static readonly DateOnly Saturday = new DateOnly(2026, 12, 05);

    /// <summary>A profile with the maximum heart rate entered, so the specs don't depend on an age.</summary>
    public static readonly Profile Entered185 = new Profile { MaxHeartRateOverride = 185 };

    /// <summary>A local time on a day.</summary>
    public static DateTimeOffset At(DateOnly day, int hour, int minute = 0)
    {
        var local = day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }

    /// <summary>Noon the day after, so <paramref name="day"/> is complete.</summary>
    public static DateTimeOffset DayAfter(DateOnly day) => At(day.AddDays(1), 12);

    /// <summary>One sample per minute from <paramref name="start"/>.</summary>
    public static HeartRate Beats(string id, DateTimeOffset start, params int[] bpm) => new HeartRate
    {
        Id = id,
        Origin = "nodomain.freeyourgadget.gadgetbridge",
        Start = start,
        End = start.AddMinutes(bpm.Length),
        Samples = bpm.Select((value, minute) => new HeartRateSample { Time = start.AddMinutes(minute).AddSeconds(20), Bpm = value }).ToArray(),
    };

    /// <summary>The same heart rate from <paramref name="from"/> up to <paramref name="to"/>, every <paramref name="every"/> minutes.</summary>
    public static HeartRate Flat(string id, DateTimeOffset from, DateTimeOffset to, int bpm, int every = 1) => new HeartRate
    {
        Id = id,
        Origin = "nodomain.freeyourgadget.gadgetbridge",
        Start = from,
        End = to,
        Samples = Enumerable.Range(0, (int)((to - from).TotalMinutes / every))
            .Select(index => new HeartRateSample { Time = from.AddMinutes(index * every), Bpm = bpm })
            .ToArray(),
    };

    /// <summary>A sleep session without stages.</summary>
    public static SleepSession Night(string id, DateTimeOffset start, DateTimeOffset end, params SleepStage[] stages) => new SleepSession
    {
        Id = id,
        Origin = "nodomain.freeyourgadget.gadgetbridge",
        Start = start,
        End = end,
        Stages = stages,
    };

    public static SleepStage Stage(DateTimeOffset start, DateTimeOffset end, int code) => new SleepStage { Start = start, End = end, Stage = code };

    /// <summary>Steps per minute from <paramref name="start"/>, as hours.</summary>
    public static StepsHour[] Steps(DateTimeOffset start, params int[] perMinute)
        => Hours(perMinute.Select((count, minute) => (start.AddMinutes(minute), count)));

    /// <summary>The same steps every minute from <paramref name="from"/> up to <paramref name="to"/>.</summary>
    public static StepsHour[] Steps(DateTimeOffset from, DateTimeOffset to, int perMinute)
        => Steps(from, Enumerable.Repeat(perMinute, (int)(to - from).TotalMinutes).ToArray());

    /// <summary>Groups minutes of steps into the hours they fall in.</summary>
    public static StepsHour[] Hours(IEnumerable<(DateTimeOffset Minute, int Steps)> minutes)
        => minutes
            .GroupBy(minute => Minutes.Of(minute.Minute).AddMinutes(-Minutes.Of(minute.Minute).Minute))
            .Select(hour =>
            {
                var counts = new int[StepsHour.MinutesPerHour];
                foreach (var (minute, steps) in hour)
                {
                    counts[Minutes.Of(minute).Minute] += steps;
                }

                return StepsHour.Create(hour.Key, counts, hour.Key).Value;
            })
            .ToArray();

    /// <summary>
    /// A complete day like the real ones: asleep from midnight to 07:00 at 55 bpm (measured every
    /// 10 minutes, as the band's "smart" setting does), then sitting at 65 bpm until 23:00, with a
    /// walk at <paramref name="walkStart"/>: its heart rate per minute, at a steady cadence.
    /// </summary>
    public static HealthHistory WalkDay(DateOnly day, DateTimeOffset walkStart, int[] walkBpm, int stepsPerMinute)
    {
        var walkEnd = walkStart.AddMinutes(walkBpm.Length);
        return new HealthHistory
        {
            HeartRates =
            [
                Flat("night", At(day, 0), At(day, 7), 55, every: 10),
                Flat("morning", At(day, 7), walkStart, 65),
                Beats("walk", walkStart, walkBpm),
                Flat("evening", walkEnd, At(day, 23), 65),
            ],
            SleepSessions = [Night("sleep", At(day, 0), At(day, 7))],
            StepHours = walkBpm.Length == 0 ? [] : Steps(walkStart, walkEnd, stepsPerMinute),
        };
    }

    /// <summary>A day without a walk.</summary>
    public static HealthHistory QuietDay(DateOnly day) => WalkDay(day, At(day, 12), [], 0);

    /// <summary>The model over some history, with the maximum heart rate entered as 185.</summary>
    public static IReadOnlyList<DailyMetrics> Run(HealthHistory history, DateTimeOffset now)
        => DailyModel.Compute(history, Entered185, now, Settings);

    /// <summary>The TRIMP the model should give a minute, with the night's 55 bpm as rest and 185 as maximum.</summary>
    public static double Trimp55(double bpm) => Trimp.PerMinute(bpm, 55, 185, Settings);

    /// <summary>Two histories as one.</summary>
    public static HealthHistory Plus(this HealthHistory history, HealthHistory other) => new HealthHistory
    {
        HeartRates = [.. history.HeartRates, .. other.HeartRates],
        SleepSessions = [.. history.SleepSessions, .. other.SleepSessions],
        StepHours = [.. history.StepHours, .. other.StepHours],
    };

    /// <summary>The same history with every list in reverse order.</summary>
    public static HealthHistory Reversed(this HealthHistory history) => new HealthHistory
    {
        HeartRates = [.. history.HeartRates.Reverse()],
        SleepSessions = [.. history.SleepSessions.Reverse()],
        StepHours = [.. history.StepHours.Reverse()],
    };
}
