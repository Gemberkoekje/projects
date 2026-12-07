namespace GemberFit.core.Model;

/// <summary>
/// Heart rate per minute (PLAN.md D24): every sample of every app between the limits, averaged per
/// minute, spikes dropped, and gaps of up to <see cref="ModelSettings.MaxGapMinutes"/> filled in.
/// A minute without a value has no coverage.
/// </summary>
public sealed class HeartRateSeries
{
    private readonly Dictionary<DateTimeOffset, double> bpm;
    private readonly HashSet<DateTimeOffset> measured;

    private HeartRateSeries(Dictionary<DateTimeOffset, double> bpm, HashSet<DateTimeOffset> measured)
    {
        this.bpm = bpm;
        this.measured = measured;
    }

    /// <summary>The minutes that have a clean measurement of their own, in order.</summary>
    public IReadOnlyList<DateTimeOffset> MeasuredMinutes { get; private init; } = [];

    /// <summary>The number of minutes with a value, measured or filled in.</summary>
    public int Count => bpm.Count;

    /// <summary>Builds the series.</summary>
    /// <param name="records">Heart-rate records of any app, in any order.</param>
    /// <param name="settings">The limits.</param>
    /// <returns>The series.</returns>
    public static HeartRateSeries Build(IEnumerable<HeartRate> records, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(settings);

        var means = MeansPerMinute(records, settings);
        var clean = WithoutSpikes(means, settings);

        var bpm = new Dictionary<DateTimeOffset, double>();
        for (var index = 0; index < clean.Count; index++)
        {
            var (minute, value) = clean[index];
            bpm[minute] = value;
            if (index > 0)
            {
                FillGap(bpm, clean[index - 1], clean[index], settings.MaxGapMinutes);
            }
        }

        return new HeartRateSeries(bpm, clean.Select(pair => pair.Minute).ToHashSet())
        {
            MeasuredMinutes = clean.Select(pair => pair.Minute).ToArray(),
        };
    }

    /// <summary>The heart rate of a minute, measured or filled in.</summary>
    /// <param name="minute">The minute (see <see cref="Minutes.Of"/>).</param>
    /// <param name="value">The beats per minute, when covered.</param>
    /// <returns>True when the minute is covered.</returns>
    public bool TryGet(DateTimeOffset minute, out double value) => bpm.TryGetValue(minute, out value);

    /// <summary>Whether a minute has a clean measurement of its own, not a filled-in value.</summary>
    /// <param name="minute">The minute.</param>
    /// <returns>True when measured.</returns>
    public bool IsMeasured(DateTimeOffset minute) => measured.Contains(minute);

    private static List<(DateTimeOffset Minute, double Bpm)> MeansPerMinute(IEnumerable<HeartRate> records, ModelSettings settings)
    {
        // Sums of whole numbers, so the means don't depend on the order the samples come in.
        var sums = new SortedDictionary<DateTimeOffset, (long Sum, int Count)>();
        foreach (var sample in records.SelectMany(record => record.Samples))
        {
            if (sample.Bpm < settings.MinBpm || sample.Bpm > settings.MaxBpm)
            {
                continue;
            }

            var minute = Minutes.Of(sample.Time);
            sums.TryGetValue(minute, out var sum);
            sums[minute] = (sum.Sum + sample.Bpm, sum.Count + 1);
        }

        return sums.Select(pair => (pair.Key, (double)pair.Value.Sum / pair.Value.Count)).ToList();
    }

    /// <summary>
    /// Drops minutes more than <see cref="ModelSettings.SpikeBpm"/> from the median of the minutes
    /// within <see cref="ModelSettings.SpikeWindowMinutes"/>, the minute itself included (the brief's
    /// "samples within ±5 minutes"). So a lone minute always stays, and of two minutes far apart
    /// neither goes: it takes a third to tell which one is the spike.
    /// </summary>
    private static List<(DateTimeOffset Minute, double Bpm)> WithoutSpikes(List<(DateTimeOffset Minute, double Bpm)> means, ModelSettings settings)
    {
        var window = TimeSpan.FromMinutes(settings.SpikeWindowMinutes);
        var clean = new List<(DateTimeOffset Minute, double Bpm)>(means.Count);
        var first = 0;
        foreach (var (minute, value) in means)
        {
            while (means[first].Minute < minute - window)
            {
                first++;
            }

            var around = new List<double>();
            for (var other = first; other < means.Count && means[other].Minute <= minute + window; other++)
            {
                around.Add(means[other].Bpm);
            }

            if (Math.Abs(value - Stats.Median(around)) <= settings.SpikeBpm)
            {
                clean.Add((minute, value));
            }
        }

        return clean;
    }

    private static void FillGap(Dictionary<DateTimeOffset, double> bpm, (DateTimeOffset Minute, double Bpm) before, (DateTimeOffset Minute, double Bpm) after, int maxGap)
    {
        var missing = (int)(after.Minute - before.Minute).TotalMinutes - 1;
        if (missing < 1 || missing > maxGap)
        {
            return;
        }

        for (var step = 1; step <= missing; step++)
        {
            bpm[before.Minute.AddMinutes(step)] = before.Bpm + ((after.Bpm - before.Bpm) * step / (missing + 1));
        }
    }
}
