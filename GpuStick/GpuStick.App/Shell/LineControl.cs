namespace GpuStick.App.Shell;

/// <summary>
/// Runs the line: lets sessions in, moves the line when something changes, and tells each session what it may do.
/// Use it from the UI thread.
/// </summary>
internal sealed class LineControl
{
    /// <summary>
    /// After a restart of the app, jobs that already run get this long to say so before another one starts. The gpu
    /// command tries every 3 seconds.
    /// </summary>
    private static readonly TimeSpan Settling = TimeSpan.FromSeconds(6);

    private readonly SwitchControl control;
    private readonly ReminderControl reminder;
    private readonly JobLog log;
    private readonly TimeProvider clock;
    private readonly GpuLine line = new();
    private readonly Dictionary<JobId, Action<ServerMessage>> sessions = [];
    private readonly Dictionary<JobId, IReadOnlyList<int>> processes = [];
    private readonly DateTimeOffset settled;

    public LineControl(SwitchControl control, ReminderControl reminder, JobLog log, TimeProvider clock)
    {
        this.control = control;
        this.reminder = reminder;
        this.log = log;
        this.clock = clock;
        settled = clock.GetLocalNow() + Settling;
        control.Changed += (_, _) => Switched();
        reminder.Changed += (_, _) => Move();
    }

    /// <summary>Raised when the line, or who has the GPU, has changed.</summary>
    public event EventHandler Changed = (_, _) => { };

    /// <summary>Raised when the last job is done, and the user, who turned on the switch while it ran, has the GPU.</summary>
    public event EventHandler GpuIsYours = (_, _) => { };

    /// <summary>The jobs that have the GPU.</summary>
    public IReadOnlyList<Job> Running => line.Running;

    /// <summary>The jobs in line.</summary>
    public IReadOnlyList<Job> Waiting => line.Waiting;

    /// <summary>When each waiting job can start, if everybody keeps to their estimate.</summary>
    public IReadOnlyList<DateTimeOffset> ExpectedStarts => line.ExpectedStarts(clock.GetLocalNow());

    /// <summary>Tells whether a waiting job can't start before the user says so, or is done with the GPU.</summary>
    /// <param name="job">The job.</param>
    /// <returns>True when it waits for the user.</returns>
    public bool WaitsForUser(Job job) => IsBlocked && !job.HasUserOk;

    /// <summary>Tells whether "Let it run now" makes sense for a waiting job: it waits for the user, and there is room.</summary>
    /// <param name="job">The job.</param>
    /// <returns>True when it would start right away.</returns>
    public bool CanLet(Job job) => WaitsForUser(job) && line.HasRoomFor(job);

    /// <summary>The session that had the GPU last, or an empty string.</summary>
    public string LastUser { get; private set; } = string.Empty;

    /// <summary>When that session was done.</summary>
    public DateTimeOffset LastUntil { get; private set; }

    /// <summary>Whether the user has the GPU: the switch is on, or a program of theirs keeps it busy.</summary>
    public bool IsBlocked => control.Current.IsOn || reminder.Current.IsNeeded;

    /// <summary>The session of each process that belongs to a running job.</summary>
    public IReadOnlyDictionary<int, string> Processes
        => line.Running.SelectMany(j => processes.GetValueOrDefault(j.Id, []), (j, id) => (id, j.Who)).DistinctBy(p => p.id).ToDictionary(p => p.id, p => p.Who);

    /// <summary>Lets a session in.</summary>
    /// <param name="job">Its job.</param>
    /// <param name="answer">Sends an answer to the session.</param>
    public void Join(Job job, Action<ServerMessage> answer)
    {
        sessions[job.Id] = answer;
        if (line.Add(job, IsBlocked) == Verdict.Ask)
        {
            Tell(new Decision(job, Verdict.Ask));
        }

        Move();
        if (line.Waiting.Any(j => j.Id == job.Id))
        {
            answer(new ServerMessage { Verdict = Verdict.Wait, Text = WhyWait() });
        }
    }

    /// <summary>Takes note of the processes of a running job.</summary>
    /// <param name="job">The job.</param>
    /// <param name="ids">Its processes.</param>
    public void Take(JobId job, IReadOnlyList<int> ids)
    {
        if (sessions.ContainsKey(job) && !ids.SequenceEqual(processes.GetValueOrDefault(job, [])))
        {
            processes[job] = ids;
            Changed(this, EventArgs.Empty);
        }
    }

    /// <summary>Takes a session out: its job is done, or it is gone.</summary>
    /// <param name="job">The job.</param>
    /// <param name="how">How it ended, for the log.</param>
    public void Leave(JobId job, string how)
    {
        if (!sessions.Remove(job))
        {
            return;
        }

        processes.Remove(job);
        var ended = line.Running.Where(j => j.Id == job).ToArray();
        line.Remove(job);
        foreach (var done in ended)
        {
            LastUser = done.Who;
            LastUntil = clock.GetLocalNow();
            log.Write($"{done.Who}: {how} after {(LastUntil - done.StartedAt).ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)} ({done.Why})");
        }

        Move();
        if (line.Running.Count == 0 && control.Current.IsOn && Array.Exists(ended, j => j.StartedAt < control.Current.Since))
        {
            GpuIsYours(this, EventArgs.Empty);
        }
    }

    /// <summary>The answer "Let it run now", for one or more jobs. They start in the order of the line, as they fit.</summary>
    /// <param name="jobs">The jobs.</param>
    public void Let(IReadOnlyList<JobId> jobs)
    {
        foreach (var job in jobs)
        {
            line.Let(job);
        }

        Move();
    }

    /// <summary>Moves the line. Also call it once after <see cref="Settling" />.</summary>
    public void Move()
    {
        if (clock.GetLocalNow() >= settled)
        {
            foreach (var decision in line.Decide(IsBlocked, clock.GetLocalNow()))
            {
                Tell(decision);
            }
        }

        Changed(this, EventArgs.Empty);
    }

    /// <summary>Calls <see cref="Move" /> when the app has settled.</summary>
    /// <returns>A task that ends after that.</returns>
    public async Task Settle()
    {
        await Task.Delay(Settling + TimeSpan.FromMilliseconds(100), clock);
        Move();
    }

    /// <summary>Says how things are, for "gpu status".</summary>
    /// <returns>The text.</returns>
    public string Describe()
    {
        var now = clock.GetLocalNow();
        var starts = ExpectedStarts;
        return string.Join('\n', [
            control.Current.IsOn ? $"Switch: on since {Words.Clock(control.Current.Since)}. The user has the GPU." : "Switch: off.",
            .. reminder.Current.IsNeeded ? [$"Busy: {reminder.Current.Program} uses the GPU heavily. The user may have forgotten the switch."] : Array.Empty<string>(),
            .. line.Running.Select(j => $"Running: {j.Who}, {j.Why} ({Words.Share(j)}). Done ~{Words.Clock(j.StartedAt + j.Estimate)} ({Words.Left(j, now)})."),
            .. line.Waiting.Select((j, i) => $"In line {i + 1}: {j.Who}, {j.Why} ({Words.Share(j)}). Needs {Words.Span(j.Estimate)}{(WaitsForUser(j) ? ", waits for the user" : $", starts ~{Words.Clock(starts[i])}")}."),
            $"A new job would {NewJob()}.",
        ]);
    }

    /// <summary>Turning the switch on is the user's last word: jobs they let run before, but that wait, ask again.</summary>
    private void Switched()
    {
        if (control.Current.IsOn)
        {
            line.AskAgain();
        }

        Move();
    }

    private string NewJob()
    {
        if (IsBlocked)
        {
            return "not start: ask the user first";
        }

        return line.Room() switch
        {
            0 => "wait in line",
            GpuLine.Everything => "start right away",
            var room => $"start right away with --share {room} or less, and wait in line otherwise",
        };
    }

    private string WhyWait()
    {
        if (IsBlocked)
        {
            var until = control.Current.IsOn ? "the user turns the switch off" : $"{reminder.Current.Program} is no longer busy";
            return $"In line. It starts by itself when {until}, or when the user clicks \"Let it run now\".";
        }

        var running = string.Join(", ", line.Running.Select(j => $"{j.Who} ({Words.Share(j)}, done ~{Words.Clock(j.StartedAt + j.Estimate)})"));
        return running.Length == 0 ? "In line. It starts in a moment." : $"In line. Running now: {running}. It starts by itself when there is room.";
    }

    private void Tell(Decision decision)
    {
        var job = decision.Job;
        var text = decision.Verdict switch
        {
            Verdict.Ask when control.Current.IsOn => "The user is using the GPU.",
            Verdict.Ask => $"{reminder.Current.Program} is using the GPU heavily. The switch is off, but the user may have forgotten it.",
            Verdict.Replaced => "Not needed any more: the same command was started again with --user-ok.",
            _ => "Started.",
        };

        log.Write(decision.Verdict switch
        {
            Verdict.Go => $"{job.Who}: started, {Words.Share(job)}, expected {Words.Span(job.Estimate)} ({job.Why}){Ok(job)}",
            Verdict.Ask => $"{job.Who}: told to ask the user ({job.Why})",
            _ => $"{job.Who}: replaced by the same command with the user's OK ({job.Why})",
        });

        if (sessions.TryGetValue(job.Id, out var answer))
        {
            answer(new ServerMessage { Verdict = decision.Verdict, Text = text });
        }

        if (decision.Verdict != Verdict.Go)
        {
            sessions.Remove(job.Id);
        }
    }

    private static string Ok(Job job)
    {
        if (job.IsLet)
        {
            return ", let through in the window";
        }

        return job.Mode == RunMode.UserOk ? ", the session says the user agreed in the chat" : string.Empty;
    }
}
