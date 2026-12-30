namespace GpuStick.App.Shell;

/// <summary>
/// Warns a session when a job of its takes much longer than expected. A session that has ended its turn only wakes
/// up when something tells it to: "gpu watch", started by a hook at the end of each turn, waits here for that.
/// Use it from the UI thread.
/// </summary>
/// <param name="line">The line.</param>
/// <param name="control">The switch.</param>
/// <param name="log">The log.</param>
/// <param name="clock">Gives the time.</param>
internal sealed class WatchControl(LineControl line, SwitchControl control, JobLog log, TimeProvider clock) : IDisposable
{
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long to keep watching for a session without a job. A script may build something first, or between two jobs;
    /// a session that doesn't use the GPU shouldn't keep a process around for ever.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromHours(1);

    private static readonly ServerMessage Nothing = new() { Verdict = Verdict.None, Text = string.Empty };

    private readonly PeriodicTimer timer = new(Pace, clock);
    private readonly LateWarnings warnings = new();
    private readonly Dictionary<SessionId, Watcher> watchers = [];

    /// <summary>The jobs that run, on both PCs.</summary>
    private IEnumerable<Job> Running => line.Running.Concat(line.There);

    /// <summary>Starts to watch for a session. The one that already did is no longer needed.</summary>
    /// <param name="session">The session.</param>
    /// <param name="answer">Sends the one answer it gets: a warning, or an empty text when there is nothing to watch.</param>
    public void Join(SessionId session, Action<ServerMessage> answer)
    {
        if (watchers.TryGetValue(session, out var before))
        {
            before.Answer(Nothing);
        }

        watchers[session] = new Watcher(answer, clock.GetLocalNow());
        Look();
    }

    /// <summary>Stops watching: the command is gone.</summary>
    /// <param name="session">The session.</param>
    /// <param name="answer">What it joined with. Another one may have taken its place.</param>
    public void Leave(SessionId session, Action<ServerMessage> answer)
    {
        if (watchers.TryGetValue(session, out var watcher) && watcher.Answer == answer)
        {
            watchers.Remove(session);
        }
    }

    /// <summary>Looks at the jobs every few seconds.</summary>
    /// <returns>A task that ends when this is disposed, or fails when something unexpected goes wrong.</returns>
    public async Task Run()
    {
        while (await timer.WaitForNextTickAsync())
        {
            Look();
        }
    }

    /// <inheritdoc />
    public void Dispose() => timer.Dispose();

    private void Look()
    {
        var now = clock.GetLocalNow();
        warnings.Keep([.. Running]);
        foreach (var (session, watcher) in watchers.ToArray())
        {
            var late = Running.Where(j => j.Session == session && warnings.IsDue(j, now)).ToArray();
            if (late.Length > 0)
            {
                watcher.Answer(new ServerMessage { Verdict = Verdict.None, Text = Warning(late, now) });
                watchers.Remove(session);
            }
            else if (Running.Concat(line.Waiting).Any(j => j.Session == session))
            {
                watchers[session] = watcher with { BusyAt = now };
            }
            else if (now - watcher.BusyAt >= Patience)
            {
                watcher.Answer(Nothing);
                watchers.Remove(session);
            }
        }
    }

    private string Warning(Job[] late, DateTimeOffset now)
    {
        foreach (var job in late)
        {
            log.Write($"{job.Who}: warned after {LateWarnings.Time(job, now)}, expected {Words.Span(job.Estimate)} ({job.Why})");
        }

        return string.Join('\n', [
            "GPU Stick: work of this session takes much longer than expected.",
            .. late.Select(j => warnings.Warn(j, now)),
            $"It still runs. {WhoWaits()}",
            "Look at its output. If it hangs, stop it; if it is still doing what you need, let it finish.",
        ]);
    }

    private string WhoWaits()
    {
        var jobs = line.Waiting.Count switch
        {
            0 => string.Empty,
            1 => "1 job",
            var count => string.Create(CultureInfo.InvariantCulture, $"{count} jobs"),
        };

        return (control.Current.IsOn, jobs.Length > 0) switch
        {
            (true, true) => $"The user is waiting, and so are {jobs} in line.",
            (true, false) => "The user is waiting.",
            (false, true) => $"In line: {jobs}.",
            _ => "Nobody is waiting.",
        };
    }

    /// <summary>A "gpu watch" that waits.</summary>
    /// <param name="Answer">Sends it an answer.</param>
    /// <param name="BusyAt">When its session last had a job, or when it started to watch.</param>
    private sealed record Watcher(Action<ServerMessage> Answer, DateTimeOffset BusyAt);
}
