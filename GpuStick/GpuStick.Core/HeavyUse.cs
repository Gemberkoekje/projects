namespace GpuStick.Core;

/// <summary>
/// The average GPU usage of each program over the last minutes. An average, because games and renders
/// go up and down all the time. Not thread safe.
/// </summary>
/// <param name="span">How far back to look.</param>
public sealed class HeavyUse(TimeSpan span)
{
    private readonly Queue<Measurement> measurements = new();

    /// <summary>Adds what the programs did in a stretch of time, and forgets what is older than the span.</summary>
    /// <param name="from">The start of the stretch: the end of the one before.</param>
    /// <param name="to">The end of the stretch.</param>
    /// <param name="programs">All programs that used the GPU, with their average in that stretch.</param>
    public void Add(DateTimeOffset from, DateTimeOffset to, IReadOnlyCollection<ProgramUsage> programs)
    {
        measurements.Enqueue(new Measurement { From = from, To = to, Programs = programs });
        while (measurements.Peek().To <= to - span)
        {
            measurements.Dequeue();
        }
    }

    /// <summary>Starts again, for when there was no measuring for a while.</summary>
    public void Clear() => measurements.Clear();

    /// <summary>Gives the averages.</summary>
    /// <returns>The programs, busiest first; none until the whole span has been measured.</returns>
    public IReadOnlyList<ProgramUsage> Averages()
    {
        if (measurements.Count == 0 || measurements.Last().To - measurements.Peek().From < span)
        {
            return [];
        }

        var total = measurements.Sum(m => m.Seconds);
        return
        [
            .. measurements
                .SelectMany(m => m.Programs, (m, p) => (p.Name, Used: p.UsagePercent * m.Seconds, p.Memory))
                .GroupBy(p => p.Name)
                .Select(p => new ProgramUsage { Name = p.Key, UsagePercent = p.Sum(m => m.Used) / total, Memory = p.Last().Memory })
                .OrderByDescending(p => p.UsagePercent),
        ];
    }

    private sealed record Measurement
    {
        public required DateTimeOffset From { get; init; }

        public required DateTimeOffset To { get; init; }

        public required IReadOnlyCollection<ProgramUsage> Programs { get; init; }

        public double Seconds => (To - From).TotalSeconds;
    }
}
