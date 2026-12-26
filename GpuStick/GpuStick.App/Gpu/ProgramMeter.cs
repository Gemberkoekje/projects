namespace GpuStick.App.Gpu;

/// <summary>
/// Measures what each program does with the GPU. The usage is an average since the measurement before.
/// Not thread safe: only the monitor's own loop uses it.
/// </summary>
internal sealed class ProgramMeter : IDisposable
{
    /// <summary>After a longer pause (the PC slept, or nobody needed it) the average would say nothing about now.</summary>
    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(30);

    private readonly GpuCounters counters = new();
    private readonly ProgramNames names = new();

    /// <summary>When the last measurement was taken.</summary>
    public DateTimeOffset MeasuredAt { get; private set; } = DateTimeOffset.MinValue;

    /// <summary>All programs that use the GPU, busiest first. Empty when the last measurement gave no usage.</summary>
    public IReadOnlyList<ProgramUsage> Programs { get; private set; } = [];

    /// <summary>Takes a measurement.</summary>
    /// <param name="now">The time.</param>
    /// <param name="sessions">The session of each process that belongs to a session's job. Those go by the name of the session.</param>
    /// <returns>True when it gives the usage since the one before; false when that was too long ago.</returns>
    public bool Measure(DateTimeOffset now, IReadOnlyDictionary<int, string> sessions)
    {
        var recent = now - MeasuredAt <= LongestPause;
        MeasuredAt = now;
        counters.Collect();
        Programs = recent ? Read(sessions) : [];
        return recent;
    }

    /// <inheritdoc />
    public void Dispose() => counters.Dispose();

    private IReadOnlyList<ProgramUsage> Read(IReadOnlyDictionary<int, string> sessions)
    {
        var engines = counters.Engines();
        var memory = counters.Memory();
        names.Refresh(engines.Concat(memory).Select(s => s.ProcessId));
        return ProgramRanking.Rank(engines, memory, id => sessions.TryGetValue(id, out var who) ? who : names.Of(id));
    }
}
