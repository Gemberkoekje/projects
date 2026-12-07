namespace GemberFit.core.Model;

/// <summary>
/// The model (PLAN.md D24–D31): from all stored heart rate, sleep and steps to one row per local
/// day, from the first day with any data up to today. A pure function of its input, so recomputing
/// gives the same rows.
/// </summary>
public static class DailyModel
{
    /// <summary>The version of the formulas; bump it with every change to them.</summary>
    public const int Version = 1;

    /// <summary>Works out every day.</summary>
    /// <param name="history">All stored data.</param>
    /// <param name="profile">What the user entered.</param>
    /// <param name="now">The current time; its local day is today, marked incomplete.</param>
    /// <param name="settings">The constants.</param>
    /// <returns>One row per day, in order; none without any data.</returns>
    public static IReadOnlyList<DailyMetrics> Compute(HealthHistory history, Profile profile, DateTimeOffset now, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(settings);

        var zone = settings.Zone();
        var heartRate = HeartRateSeries.Build(history.HeartRates, settings);
        var steps = StepCounts.Build(history.StepHours);
        var sleep = SleepDays.Build(history.SleepSessions, zone);
        var stepLock = StepLock.Find(heartRate, steps, settings);
        var resting = RestingHeartRates.Build(sleep, heartRate, settings);
        var max = MaxHeartRate.For(profile, MaxHeartRate.Measured(heartRate, stepLock, settings), settings);

        var first = FirstDay(heartRate, steps, sleep, zone);
        var today = Minutes.DayOf(now, zone);
        if (first > today)
        {
            return [];
        }

        var meter = new DayMeter(heartRate, steps, sleep, stepLock, resting, max, settings, zone);
        var measures = new List<DayMeasure>();
        for (var day = first; day <= today; day = day.AddDays(1))
        {
            measures.Add(meter.Measure(day));
        }

        var loads = Loads(measures, meter.StepsFactor(), settings);
        return Rows(measures, loads, sleep, resting, max, today, settings);
    }

    private static DateOnly FirstDay(HeartRateSeries heartRate, StepCounts steps, SleepDays sleep, TimeZoneInfo zone)
    {
        var first = sleep.FirstDay();
        if (heartRate.MeasuredMinutes.Count > 0)
        {
            first = Min(first, Minutes.DayOf(heartRate.MeasuredMinutes[0], zone));
        }

        if (steps.First != DateTimeOffset.MaxValue)
        {
            first = Min(first, Minutes.DayOf(steps.First, zone));
        }

        return first;
    }

    private static DateOnly Min(DateOnly left, DateOnly right) => left < right ? left : right;

    /// <summary>Each day's load and its source (D28); a day without data takes the median of the days before.</summary>
    private static List<(double Load, LoadSource Source)> Loads(List<DayMeasure> measures, double stepsFactor, ModelSettings settings)
    {
        var loads = new List<(double Load, LoadSource Source)>(measures.Count);
        foreach (var measure in measures)
        {
            if (measure.CoveredMinutes == 0 && measure.AwakeSteps == 0)
            {
                var before = loads.TakeLast(settings.EstimateDays).Select(load => load.Load).ToArray();
                loads.Add((before.Length == 0 ? 0 : Stats.Median(before), LoadSource.Estimate));
            }
            else if (measure.CoveredMinutes == 0)
            {
                loads.Add((measure.AwakeSteps * stepsFactor, LoadSource.Steps));
            }
            else if (measure.CoveredMinutes / 60.0 < settings.LowCoverageHours)
            {
                loads.Add((measure.HeartRateLoad + (measure.UncoveredSteps * stepsFactor), LoadSource.HeartRateAndSteps));
            }
            else
            {
                loads.Add((measure.HeartRateLoad, LoadSource.HeartRate));
            }
        }

        return loads;
    }

    /// <summary>Buffer, fatigue and readiness per day (D29), seeded with the mean load of the first days.</summary>
    private static DailyMetrics[] Rows(
        List<DayMeasure> measures,
        List<(double Load, LoadSource Source)> loads,
        SleepDays sleep,
        RestingHeartRates resting,
        MaxHeartRate max,
        DateOnly today,
        ModelSettings settings)
    {
        var seed = loads.Take(Math.Max(1, settings.SeedDays)).Average(load => load.Load);
        var buffer = seed;
        var fatigue = seed;
        var bufferRate = 1 - Math.Exp(-1 / settings.BufferDays);
        var fatigueRate = 1 - Math.Exp(-1 / settings.FatigueDays);

        var rows = new DailyMetrics[measures.Count];
        for (var index = 0; index < measures.Count; index++)
        {
            var measure = measures[index];
            var (load, source) = loads[index];
            buffer += (load - buffer) * bufferRate;
            fatigue += (load - fatigue) * fatigueRate;

            var night = resting.Night(measure.Day);
            var asleep = sleep.AsleepMinutes(measure.Day);
            rows[index] = new DailyMetrics
            {
                Id = DailyMetrics.IdFor(measure.Day),
                Date = measure.Day,
                Complete = measure.Day < today,
                Load = Stats.Round(load, 2),
                LoadSource = source,
                Buffer = Stats.Round(buffer, 2),
                Fatigue = Stats.Round(fatigue, 2),
                Form = Stats.Round(buffer - fatigue, 2),
                Readiness = Readiness.Of(buffer, fatigue, night, measure.RestingBaseline, asleep, settings),
                CoverageHours = Stats.Round(measure.CoveredMinutes / 60.0, 2),
                Steps = measure.Steps,
                StepLockMinutes = measure.StepLockMinutes,
                SleepMinutes = asleep,
                RestingHeartRate = Stats.Round(night, 1),
                RestingBaseline = Stats.Round(measure.RestingBaseline, 1),
                MaxHeartRate = max.Value,
                MaxHeartRateSource = max.Source,
                ModelVersion = Version,
            };
        }

        return rows;
    }
}
