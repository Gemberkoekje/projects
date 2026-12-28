namespace GpuStick.App.Shell;

/// <summary>
/// Runs the line: lets sessions in, moves the line when something changes, and tells each session what it may do.
/// Use it from the UI thread.
/// </summary>
internal sealed class LineControl : IDisposable
{
    /// <summary>
    /// After a restart of the app, jobs that already run get this long to say so before another one starts. The gpu
    /// command tries every 3 seconds.
    /// </summary>
    private static readonly TimeSpan Settling = TimeSpan.FromSeconds(6);

    /// <summary>How often to look whether there is enough memory by now for a job in line.</summary>
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(2);

    private readonly SwitchControl control;
    private readonly ReminderControl reminder;
    private readonly JobLog log;
    private readonly TimeProvider clock;
    private readonly PeriodicTimer timer;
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
        timer = new PeriodicTimer(Pace, clock);
        settled = clock.GetLocalNow() + Settling;
        Measure();
        control.Changed += (_, _) => Switched();
        reminder.Changed += (_, _) => Move();
    }

    /// <summary>Raised when the line, or who has the GPU, has changed.</summary>
    public event EventHandler Changed = (_, _) => { };

    /// <summary>Raised when the last job is done, and the user, who turned on the switch while it ran, has the GPU.</summary>
    public event EventHandler GpuIsYours = (_, _) => { };

    /// <summary>The jobs that run.</summary>
    public IReadOnlyList<Job> Running => line.Running;

    /// <summary>The memory of the PC, as it was last measured.</summary>
    public PcMemory Memory => line.Memory;

    /// <summary>The jobs in line, in the order they asked.</summary>
    public IReadOnlyList<Job> Waiting => line.Waiting;

    /// <summary>The jobs in line in the order they will start, with when that is if everybody keeps to their estimate.</summary>
    public IReadOnlyList<(Job Job, DateTimeOffset Start)> InOrder => line.InOrder(clock.GetLocalNow());

    /// <summary>Gives the jobs that have the GPU.</summary>
    /// <returns>The jobs.</returns>
    public IReadOnlyList<Job> OnGpu() => [.. line.Running.Where(j => j.UsesGpu)];

    /// <summary>Tells whether a waiting job can't start before the user says so, or is done with the GPU.</summary>
    /// <param name="job">The job.</param>
    /// <returns>True when it waits for the user.</returns>
    public bool WaitsForUser(Job job) => !job.HasUserOk && (IsBlocked || line.IsShort(job));

    /// <summary>Tells whether a job can't start because the user's own programs use the memory.</summary>
    /// <param name="job">The job.</param>
    /// <returns>True when other jobs can't make enough room.</returns>
    public bool IsShort(Job job) => line.IsShort(job);

    /// <summary>Works out how long jobs take together: side by side where they fit.</summary>
    /// <param name="jobs">The jobs, at least one.</param>
    /// <returns>The time from the first start to the last end.</returns>
    public TimeSpan Together(IReadOnlyList<Job> jobs) => line.Together(jobs);

    /// <summary>
    /// Tells whether "Let it run now" makes sense for a waiting job: it waits for the user, and there is room. One that is
    /// short of memory can always be let: smaller jobs keep passing it, and then it goes before them.
    /// </summary>
    /// <param name="job">The job.</param>
    /// <returns>True when it would start right away, or right after the jobs that need memory now.</returns>
    public bool CanLet(Job job) => WaitsForUser(job) && (line.IsShort(job) || line.HasRoomFor(job));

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
            log.Write($"{job.Who}: in line, {Words.Share(job)}, expected {Words.Span(job.Estimate)} ({job.Why})");
            answer(new ServerMessage { Verdict = Verdict.Wait, Text = WhyWait(job) });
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
    /// <param name="most">The most memory it used in GB, or 0 when that isn't known.</param>
    public void Leave(JobId job, string how, double most)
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
            var now = clock.GetLocalNow();
            (LastUser, LastUntil) = done.UsesGpu ? (done.Who, now) : (LastUser, LastUntil);
            log.Write($"{done.Who}: {how} after {(now - done.StartedAt).ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)}{(most >= 0.1 ? $", used at most {Words.Memory(most)} of memory" : string.Empty)} ({done.Why})");
        }

        Move();
        if (OnGpu().Count == 0 && control.Current.IsOn && Array.Exists(ended, j => j.UsesGpu && j.StartedAt < control.Current.Since))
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

    /// <summary>Measures the memory, for what the window shows. The line itself measures before each decision.</summary>
    public void Measure() => line.Measured(MemoryMeter.Read(line.Running.ToDictionary(j => j.Id, j => processes.GetValueOrDefault(j.Id, []))));

    /// <summary>Moves the line. Also call it once after <see cref="Settling" />.</summary>
    public void Move()
    {
        Measure();
        if (clock.GetLocalNow() >= settled)
        {
            foreach (var decision in line.Decide(IsBlocked, clock.GetLocalNow()))
            {
                Tell(decision);
            }
        }

        Changed(this, EventArgs.Empty);
    }

    /// <summary>Moves the line every few seconds while a job in line needs memory: any program can take it or give it back.</summary>
    /// <returns>A task that ends when this is disposed, or fails when something unexpected goes wrong.</returns>
    public async Task Run()
    {
        while (await timer.WaitForNextTickAsync())
        {
            if (line.Waiting.Any(j => j.NeedsMemory))
            {
                Move();
            }
        }
    }

    /// <inheritdoc />
    public void Dispose() => timer.Dispose();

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
        Measure();
        var now = clock.GetLocalNow();
        return string.Join('\n', [
            control.Current.IsOn ? $"Switch: on since {Words.Clock(control.Current.Since)}. The user has the GPU." : "Switch: off.",
            .. reminder.Current.IsNeeded ? [$"Busy: {reminder.Current.Program} uses the GPU heavily. The user may have forgotten the switch."] : Array.Empty<string>(),
            .. line.Running.Select(j => $"Running: {j.Who}, {j.Why} ({Words.Share(j)}{(j.NeedsMemory ? $", uses {Words.Memory(Memory.TakenBy(j))} now" : string.Empty)}). Done ~{Words.Clock(j.StartedAt + j.Estimate)} ({Words.Left(j, now)})."),
            .. InOrder.Select((w, i) => $"In line {i + 1}: {w.Job.Who}, {w.Job.Why} ({Words.Share(w.Job)}). Needs {Words.Span(w.Job.Estimate)}{(WaitsForUser(w.Job) ? ", waits for the user" : $", starts ~{Words.Clock(w.Start)}")}."),
            $"A new job would {NewJob()}.",
            string.Create(CultureInfo.InvariantCulture, $"Memory of the PC: {Memory.Used:0.0} of {Memory.Total:0.0} GB used. {NewMemory()}"),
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
            0 => "wait in line; a short one can go ahead of longer ones",
            GpuLine.Everything => "start right away",
            var room => $"start right away with --share {room} or less, and wait in line otherwise",
        };
    }

    private string NewMemory() => (IsBlocked, line.MemoryRoom()) switch
    {
        (true, _) => string.Empty,
        (_, < 0.1) => "A new job that needs memory would wait in line.",
        (_, var room) => $"A new job can get {Words.Memory(room)} right away.",
    };

    /// <summary>Says why there is too little memory for a job, such as "It needs 12 GB of memory, and 7 GB is free.".</summary>
    private string HowShort(Job job) => $"It needs {Words.Memory(job.Memory)} of memory, and {Words.Memory(Memory.Free)} is free. {Words.Memory(PcMemory.KeptFree)} of that stays free for the user.";

    private string WhyWait(Job job)
    {
        if (IsBlocked)
        {
            var until = control.Current.IsOn ? "the user turns the switch off" : $"{reminder.Current.Program} is no longer busy";
            return $"In line. It starts by itself when {until}, or when the user clicks \"Let it run now\".";
        }

        if (line.IsShort(job) && !job.HasUserOk)
        {
            return $"In line. {HowShort(job)} It starts by itself when there is enough, or when the user clicks \"Let it run now\".";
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
            Verdict.Ask when !IsBlocked => $"{HowShort(job)} The programs of the user have the rest.",
            Verdict.Ask => $"{reminder.Current.Program} is using the GPU heavily. The switch is off, but the user may have forgotten it.",
            Verdict.Replaced => "Not needed any more: the same command was started again with --user-ok.",
            _ => "Started.",
        };

        log.Write(decision.Verdict switch
        {
            Verdict.Go => $"{job.Who}: started{Waited(job)}, {Words.Share(job)}, expected {Words.Span(job.Estimate)} ({job.Why}){Ok(job)}",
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

    /// <summary>Says how long a job was in line, such as " after 0:14:02 in line".</summary>
    private static string Waited(Job job)
    {
        var waited = job.StartedAt - job.AskedAt;
        return waited < TimeSpan.FromSeconds(1) ? string.Empty : $" after {waited.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)} in line";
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
