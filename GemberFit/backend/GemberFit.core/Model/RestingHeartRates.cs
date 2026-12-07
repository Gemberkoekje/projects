namespace GemberFit.core.Model;

/// <summary>
/// Resting heart rate worked out per night (PLAN.md D26): the lowest average over
/// <see cref="ModelSettings.RestingWindowMinutes"/> covered minutes in a row during a sleep session,
/// for the day the night ends on. The band's own resting-heart-rate records are not used.
/// </summary>
public sealed class RestingHeartRates
{
    private readonly SortedDictionary<DateOnly, double> nights;
    private readonly ModelSettings settings;

    private RestingHeartRates(SortedDictionary<DateOnly, double> nights, ModelSettings settings)
    {
        this.nights = nights;
        this.settings = settings;
    }

    /// <summary>Works out every night.</summary>
    /// <param name="sleep">Sleep per day.</param>
    /// <param name="heartRate">Heart rate per minute.</param>
    /// <param name="settings">The window and the default.</param>
    /// <returns>The resting heart rates.</returns>
    public static RestingHeartRates Build(SleepDays sleep, HeartRateSeries heartRate, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(sleep);
        ArgumentNullException.ThrowIfNull(heartRate);
        ArgumentNullException.ThrowIfNull(settings);

        var nights = new SortedDictionary<DateOnly, double>();
        foreach (var day in sleep.Days)
        {
            var lowest = sleep.EndingOn(day).Select(session => Lowest(session, heartRate, settings.RestingWindowMinutes)).Min();
            if (lowest < double.MaxValue)
            {
                nights[day] = lowest;
            }
        }

        return new RestingHeartRates(nights, settings);
    }

    /// <summary>The resting heart rate of the night that ends on a day.</summary>
    /// <param name="day">The date.</param>
    /// <returns>The beats per minute; 0 when that night has too little heart rate.</returns>
    public double Night(DateOnly day) => nights.TryGetValue(day, out var bpm) ? bpm : 0;

    /// <summary>
    /// The baseline for a day: the median of the nights in the <see cref="ModelSettings.RestingBaselineDays"/>
    /// days before it. Without any, the latest night before it; before the first night, the first
    /// night; without any night at all, <see cref="ModelSettings.DefaultRestingHeartRate"/>.
    /// </summary>
    /// <param name="day">The date.</param>
    /// <returns>The beats per minute.</returns>
    public double Baseline(DateOnly day)
    {
        var from = day.AddDays(-settings.RestingBaselineDays);
        var recent = nights.Where(night => night.Key >= from && night.Key < day).Select(night => night.Value).ToArray();
        if (recent.Length > 0)
        {
            return Stats.Median(recent);
        }

        var before = nights.Where(night => night.Key < day).Select(night => night.Value).ToArray();
        if (before.Length > 0)
        {
            return before[^1];
        }

        return nights.Count > 0 ? nights.Values.First() : settings.DefaultRestingHeartRate;
    }

    private static double Lowest(SleepSession session, HeartRateSeries heartRate, int length)
    {
        var lowest = double.MaxValue;
        var window = new Queue<double>(length + 1);
        foreach (var minute in Minutes.Between(session.Start, session.End))
        {
            if (!heartRate.TryGet(minute, out var bpm))
            {
                window.Clear();
                continue;
            }

            window.Enqueue(bpm);
            if (window.Count > length)
            {
                window.Dequeue();
            }

            // Summed afresh each time, so no rounding builds up over the night.
            if (window.Count == length)
            {
                lowest = Math.Min(lowest, window.Sum() / length);
            }
        }

        return lowest;
    }
}
