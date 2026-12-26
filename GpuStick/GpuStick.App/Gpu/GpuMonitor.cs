namespace GpuStick.App.Gpu;

/// <summary>
/// Reads the GPU on a background thread. Every second while somebody is looking. Otherwise it keeps the usage
/// graph going, and while <see cref="Guarding" /> it measures the programs every ten seconds: they cost far more
/// to read than the rest.
/// </summary>
/// <param name="clock">Gives the time.</param>
/// <param name="publish">Receives each new status while somebody is looking, on the background thread.</param>
/// <param name="averaged">
/// Receives the average usage of the programs over <see cref="HeavySpan" /> after each measurement while guarding, on the
/// background thread. Empty when there is no measurement of that whole time.
/// </param>
internal sealed class GpuMonitor(TimeProvider clock, Action<GpuStatus> publish, Action<IReadOnlyList<ProgramUsage>> averaged) : IDisposable
{
    private const int ProgramCount = 3;
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan GuardPace = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan HistorySpan = TimeSpan.FromMinutes(5);

    private readonly CancellationTokenSource stop = new();
    private readonly SemaphoreSlim wake = new(0);
    private volatile bool watched;
    private volatile bool guarding;
    private volatile IReadOnlyDictionary<int, string> sessions = new Dictionary<int, string>();
    private volatile IReadOnlyList<GpuReading> latest = [];

    /// <summary>How long a program must use the GPU heavily before the app asks about it.</summary>
    public static TimeSpan HeavySpan { get; } = TimeSpan.FromMinutes(2);

    /// <summary>Whether somebody is looking. Can be set from any thread; turning it on gives a new status right away.</summary>
    public bool Watched
    {
        get
        {
            return watched;
        }

        set
        {
            if (watched != value)
            {
                watched = value;
                wake.Release();
            }
        }
    }

    /// <summary>Whether to look out for programs that use the GPU heavily. Can be set from any thread.</summary>
    public bool Guarding
    {
        get => guarding;
        set => guarding = value;
    }

    /// <summary>The session of each process that belongs to a session's job. Can be set from any thread, to a new dictionary.</summary>
    public IReadOnlyDictionary<int, string> Sessions
    {
        get => sessions;
        set => sessions = value;
    }

    /// <summary>The latest reading, or none when the last one failed. Can be read from any thread.</summary>
    public IReadOnlyList<GpuReading> Latest => latest;

    /// <summary>Starts reading. Call it once.</summary>
    /// <returns>A task that ends when the monitor is disposed, and fails when reading fails in an unexpected way.</returns>
    public Task Run() => Task.Run(() => Loop(stop.Token), CancellationToken.None);

    /// <inheritdoc />
    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
        wake.Dispose();
    }

    private async Task Loop(CancellationToken cancellation)
    {
        using var nvml = new NvmlReader();
        using var meter = new ProgramMeter();
        var history = new UsageHistory(HistorySpan);
        var heavy = new HeavyUse(HeavySpan);

        try
        {
            while (true)
            {
                var now = clock.GetLocalNow();
                var reading = nvml.Read();
                latest = reading.IsValid ? [reading.Value] : [];
                if (reading.IsValid)
                {
                    history.Add(now, reading.Value.UsagePercent);
                }

                var (looking, guard) = (watched, guarding);
                if (looking || (guard && now - meter.MeasuredAt >= GuardPace))
                {
                    Measure(meter, heavy, now, guard);
                }

                if (looking)
                {
                    publish(new GpuStatus { Reading = reading, History = history.Points(now), Programs = [.. meter.Programs.Take(ProgramCount)] });
                }

                await wake.WaitAsync(Pace, cancellation).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The app is closing.
        }
    }

    private void Measure(ProgramMeter meter, HeavyUse heavy, DateTimeOffset now, bool guard)
    {
        var from = meter.MeasuredAt;
        var known = sessions;
        if (meter.Measure(now, known) && guard)
        {
            // The work of a session, or of the desktop itself, is no sign that the user forgot the switch.
            heavy.Add(from, now, [.. meter.Programs.Where(p => p.Name != ProgramNames.Desktop && !known.Values.Contains(p.Name))]);
        }
        else
        {
            heavy.Clear();
        }

        if (guard)
        {
            averaged(heavy.Averages());
        }
    }
}
