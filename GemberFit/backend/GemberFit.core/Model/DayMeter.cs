namespace GemberFit.core.Model;

/// <summary>What one local day measured, before the missing parts are filled in.</summary>
internal sealed record DayMeasure
{
    public DateOnly Day { get; init; }

    public int Steps { get; init; }

    public int AwakeSteps { get; init; }

    /// <summary>The steps of the waking minutes without heart rate.</summary>
    public int UncoveredSteps { get; init; }

    /// <summary>The waking minutes with heart rate.</summary>
    public int CoveredMinutes { get; init; }

    /// <summary>The TRIMP of the covered waking minutes.</summary>
    public double HeartRateLoad { get; init; }

    public int StepLockMinutes { get; init; }

    public double RestingBaseline { get; init; }
}

/// <summary>
/// Walks the waking minutes of each local day (PLAN.md D25, D28), adding TRIMP per covered minute
/// and the steps of the uncovered ones. On the way it sums the fully covered waking hours, which
/// give the TRIMP per step.
/// </summary>
internal sealed class DayMeter(
    HeartRateSeries heartRate,
    StepCounts steps,
    SleepDays sleep,
    IReadOnlySet<DateTimeOffset> stepLock,
    RestingHeartRates resting,
    MaxHeartRate max,
    ModelSettings settings,
    TimeZoneInfo zone)
{
    private readonly SortedDictionary<DateTimeOffset, (int Minutes, double Load, long Steps)> hours = [];

    /// <summary>
    /// The TRIMP per step over all fully covered waking hours measured so far, or
    /// <see cref="ModelSettings.DefaultStepsFactor"/> while they have no steps.
    /// </summary>
    /// <returns>The factor.</returns>
    public double StepsFactor()
    {
        var load = 0.0;
        var stepCount = 0L;
        foreach (var hour in hours.Values.Where(hour => hour.Minutes == StepsHour.MinutesPerHour))
        {
            load += hour.Load;
            stepCount += hour.Steps;
        }

        return stepCount == 0 ? settings.DefaultStepsFactor : load / stepCount;
    }

    /// <summary>Measures one day.</summary>
    /// <param name="day">The date.</param>
    /// <returns>What it measured.</returns>
    public DayMeasure Measure(DateOnly day)
    {
        var rest = resting.Baseline(day);
        var total = 0;
        var awake = 0;
        var uncovered = 0;
        var covered = 0;
        var load = 0.0;
        var locked = 0;
        foreach (var minute in Minutes.Between(Minutes.StartOf(day, zone), Minutes.StartOf(day.AddDays(1), zone)))
        {
            var count = steps.At(minute);
            total += count;
            if (!sleep.IsAwake(minute))
            {
                continue;
            }

            awake += count;
            if (!heartRate.TryGet(minute, out var bpm))
            {
                uncovered += count;
                continue;
            }

            var isLocked = stepLock.Contains(minute);
            var trimp = Trimp.PerMinute(bpm, rest, max.Value, settings) * (isLocked ? settings.StepLockWeight : 1);
            covered++;
            load += trimp;
            locked += isLocked ? 1 : 0;
            AddToHour(minute, trimp, count);
        }

        return new DayMeasure
        {
            Day = day,
            Steps = total,
            AwakeSteps = awake,
            UncoveredSteps = uncovered,
            CoveredMinutes = covered,
            HeartRateLoad = load,
            StepLockMinutes = locked,
            RestingBaseline = rest,
        };
    }

    private void AddToHour(DateTimeOffset minute, double trimp, int count)
    {
        var start = new DateTimeOffset(minute.UtcTicks - (minute.UtcTicks % TimeSpan.TicksPerHour), TimeSpan.Zero);
        hours.TryGetValue(start, out var hour);
        hours[start] = (hour.Minutes + 1, hour.Load + trimp, hour.Steps + count);
    }
}
