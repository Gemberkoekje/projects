using System.ComponentModel;
using System.Windows.Media;

namespace GpuStick.App;

/// <summary>What the window shows, as text and numbers ready to display. Use it from the UI thread.</summary>
internal sealed class MainModel : INotifyPropertyChanged
{
    private const double Gigabyte = 1024 * 1024 * 1024;
    private const int ProgramRows = 3;

    private static readonly PropertyChangedEventArgs Everything = new(string.Empty);
    private static readonly ProgramRow NoProgram = new() { Name = "–", Usage = string.Empty, Memory = string.Empty };

    private readonly SwitchControl control;
    private readonly ReminderControl reminder;
    private readonly LineControl line;
    private readonly TimeProvider clock;
    private readonly HashSet<string> unfolded = [];
    private string readingProblem = string.Empty;
    private IReadOnlyList<HolderRow> holders = [];
    private IReadOnlyList<HolderRow> memoryJobs = [];
    private double freeMemory;
    private IReadOnlyList<WaitingRow> waiting = [];

    public MainModel(SwitchControl control, ReminderControl reminder, LineControl line, TimeProvider clock)
    {
        this.control = control;
        this.reminder = reminder;
        this.line = line;
        this.clock = clock;
        TurnOn = new Command(_ => reminder.TurnOn());
        NotMe = new Command(_ => reminder.AnswerNotMe());
        Let = new Command(row => line.Let(row is WaitingRow session ? session.ToLet : [((WaitingJob)row).Id]));
        Fold = new Command(session => Turn((string)session));
        control.Changed += (_, _) => PropertyChanged(this, Everything);
        reminder.Changed += (_, _) => PropertyChanged(this, Everything);
        line.Changed += (_, _) =>
        {
            unfolded.IntersectWith(line.Waiting.CountBy(j => j.Who).Where(s => s.Value > 1).Select(s => s.Key));
            PropertyChanged(this, Everything);
        };
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler PropertyChanged = (_, _) => { };

    /// <summary>The switch. Setting it moves and saves it.</summary>
    public bool IsOn
    {
        get => control.Current.IsOn;
        set => control.Turn(value);
    }

    /// <summary>The line under the switch: what it means right now.</summary>
    public string SwitchText
    {
        get
        {
            if (!IsOn)
            {
                return HasReminder ? $"Off, but Claude asks first while {reminder.Current.Program} is busy." : "Off. Claude can start GPU work.";
            }

            if (line.OnGpu().Count == 0)
            {
                return $"On since {Moment(control.Current.Since.ToLocalTime())}. Claude asks first.";
            }

            // The ones that run, and the ones that start by themselves because the user let them.
            var ends = line.OnGpu().Select(j => (j.Who, End: j.StartedAt + j.Estimate))
                .Concat(line.Waiting.Zip(line.ExpectedStarts, (j, start) => (Job: j, End: start + j.Estimate)).Where(w => w.Job.UsesGpu && !line.WaitsForUser(w.Job)).Select(w => (w.Job.Who, w.End)))
                .ToArray();
            var who = ends.DistinctBy(e => e.Who).Count() == 1 ? $"{ends[0].Who} is" : "the sessions are";
            return $"On. Yours when {who} done, ~{Words.Clock(ends.Max(e => e.End))}.";
        }
    }

    /// <summary>Who has the GPU: the user, nobody, or one or more sessions.</summary>
    public IReadOnlyList<HolderRow> Holders => holders = Keep(holders, line.OnGpu().Count > 0 ? [.. line.OnGpu().Select(j => Session(j, Words.Share(j)))] : [Nobody()]);

    /// <summary>The share of the PC's memory in use, 0 to 100.</summary>
    public double PcMemoryUsed => 100 * line.Memory.Used / line.Memory.Total;

    /// <summary>The PC's memory in use as text, such as "23 of 32 GB".</summary>
    public string PcMemoryText => Text($"{line.Memory.Used:0} of {line.Memory.Total:0} GB");

    /// <summary>The jobs that need memory but not the GPU, with what they use now.</summary>
    public IReadOnlyList<HolderRow> MemoryJobs
        => memoryJobs = Keep(memoryJobs, [.. line.Running.Where(j => !j.UsesGpu).Select(j => Session(j, Words.Memory(line.Memory.TakenBy(j))))]);

    /// <summary>The title above the line.</summary>
    public string WaitingTitle => line.Waiting.Any(line.WaitsForUser) ? "Waiting for you" : "Next in line";

    /// <summary>Whether somebody waits.</summary>
    public bool HasWaiting => line.Waiting.Count > 0;

    /// <summary>The sessions in line, each at the place of its first job.</summary>
    public IReadOnlyList<WaitingRow> Waiting
        => waiting = Keep(waiting, [.. line.Waiting.Zip(line.ExpectedStarts).GroupBy(w => w.First.Who).Select(s => InLine([.. s]))]);

    /// <summary>The answer "Let it run now", for a <see cref="WaitingRow" /> or a <see cref="WaitingJob" />.</summary>
    public Command Let { get; }

    /// <summary>Shows or hides the jobs of a session.</summary>
    public Command Fold { get; }

    /// <summary>Whether to ask "Did you forget the switch?".</summary>
    public bool HasReminder => reminder.Current.IsNeeded;

    /// <summary>Why the app asks: which program uses the GPU, and for how long.</summary>
    public string ReminderText => $"{reminder.Current.Program} has used the GPU heavily for {Duration(clock.GetLocalNow() - reminder.Current.Since)}.";

    /// <summary>The answer "Turn it on".</summary>
    public Command TurnOn { get; }

    /// <summary>The answer "Not me".</summary>
    public Command NotMe { get; }

    /// <summary>What is wrong, or an empty string.</summary>
    public string Problem => string.Join(Environment.NewLine, new[] { control.Problem, reminder.Problem, readingProblem }.Where(p => p.Length > 0));

    /// <summary>The name of the card.</summary>
    public string GpuName { get; private set; } = "GPU";

    /// <summary>The usage, 0 to 100.</summary>
    public double Usage { get; private set; }

    /// <summary>The usage as text.</summary>
    public string UsageText { get; private set; } = "–";

    /// <summary>The share of the memory in use, 0 to 100.</summary>
    public double Memory { get; private set; }

    /// <summary>The memory as text, such as "2.6 of 8.0 GB".</summary>
    public string MemoryText { get; private set; } = "–";

    /// <summary>The temperature.</summary>
    public string Temperature { get; private set; } = "–";

    /// <summary>The power it draws.</summary>
    public string Power { get; private set; } = "–";

    /// <summary>The fan speed.</summary>
    public string Fan { get; private set; } = "–";

    /// <summary>The usage graph, in the coordinates of the graph's 318 by 40 canvas.</summary>
    public PointCollection Graph { get; private set; } = [];

    /// <summary>The busiest programs. Always the same number of rows, so the window doesn't jump.</summary>
    public IReadOnlyList<ProgramRow> Programs { get; private set; } = [NoProgram, NoProgram, NoProgram];

    /// <summary>Takes over a new status.</summary>
    /// <param name="status">What the monitor read.</param>
    public void Show(GpuStatus status)
    {
        readingProblem = string.Join(' ', status.Reading.Messages.Select(m => m.Message));
        if (status.Reading.IsValid)
        {
            Show(status.Reading.Value);
        }
        else
        {
            Usage = 0;
            Memory = 0;
            UsageText = MemoryText = Temperature = Power = Fan = "–";
        }

        Graph = [.. status.History.Select(p => new System.Windows.Point(p.X * 318, 39 - (p.Y * 37)))];
        Programs = [.. status.Programs.Select(Row).Concat(Enumerable.Repeat(NoProgram, ProgramRows)).Take(ProgramRows)];
        PropertyChanged(this, Everything);
    }

    private void Show(GpuReading reading)
    {
        GpuName = reading.Name;
        Usage = reading.UsagePercent;
        UsageText = Text($"{reading.UsagePercent:0}%");
        Memory = 100 * reading.MemoryUsed / reading.MemoryTotal;
        MemoryText = Text($"{reading.MemoryUsed / Gigabyte:0.0} of {reading.MemoryTotal / Gigabyte:0.0} GB");
        Temperature = Text($"{reading.TemperatureCelsius:0} °C");
        Power = Text($"{reading.PowerWatts:0} W");
        Fan = Text($"{reading.FanPercent:0}%");
    }

    /// <summary>
    /// Keeps the rows that are on screen when nothing changed. New ones every second would swallow a click on a
    /// button that is replaced between pressing and releasing the mouse.
    /// </summary>
    private static IReadOnlyList<T> Keep<T>(IReadOnlyList<T> shown, IReadOnlyList<T> now) => shown.SequenceEqual(now) ? shown : now;

    private HolderRow Session(Job job, string share) => new()
    {
        Kind = Holder.Session,
        Title = job.Who,
        Share = share,
        Note = job switch
        {
            _ when IsOn && job.StartedAt < control.Current.Since => $"Finishing: {job.Why}",
            { UsesGpu: false, IsMemoryExclusive: true } => $"Exclusive: {job.Why}",
            _ => job.Why,
        },
        When = $"done ~{Words.Clock(job.StartedAt + job.Estimate)}",
        WhenNote = Words.Left(job, clock.GetLocalNow()),
    };

    private HolderRow Nobody()
    {
        if (IsOn)
        {
            return new HolderRow { Kind = Holder.You, Title = "You", Note = line.LastUntil > control.Current.Since ? $"{line.LastUser} finished at {Words.Clock(line.LastUntil)}" : string.Empty };
        }

        return new HolderRow { Kind = Holder.Free, Title = "Free", Note = line.LastUser.Length > 0 ? $"Last used by {line.LastUser}, until {Words.Clock(line.LastUntil)}" : string.Empty };
    }

    private WaitingRow InLine((Job Job, DateTimeOffset Start)[] session)
    {
        var jobs = Array.ConvertAll(session, w => w.Job);
        var first = jobs[0];
        var asking = Array.FindAll(jobs, line.WaitsForUser);
        var canLet = asking.Length > 0 && line.CanLet(asking[0]);
        var isMixed = Array.Exists(jobs, j => Words.Share(j) != Words.Share(first));
        var needs = $"needs {Words.Span(line.Together(jobs))}";
        return new WaitingRow
        {
            Title = first.Who,
            Share = isMixed ? string.Empty : Words.Share(first),
            Note = jobs.Length == 1 ? first.Why : Text($"{jobs.Length} jobs"),
            Problem = HowShort(Array.FindAll(asking, line.IsShort)),
            When = asking.Length > 0 ? needs : $"starts ~{Words.Clock(session.Min(w => w.Start))}",
            WhenNote = asking.Length > 0 ? $"asked {Words.Clock(asking[0].AskedAt)}" : needs,
            LetText = canLet ? LetText(asking.Length, jobs.Length) : string.Empty,
            ToLet = canLet ? Array.ConvertAll(asking, j => j.Id) : [],
            FoldText = (jobs.Length, unfolded.Contains(first.Who)) switch
            {
                (1, _) => string.Empty,
                (_, true) => "Hide them",
                _ => "Show them",
            },
            Jobs = jobs.Length > 1 && unfolded.Contains(first.Who) ? Array.ConvertAll(session, w => Line(w.Job, w.Start, isMixed)) : [],
        };
    }

    /// <summary>
    /// Says that jobs need more memory than there is. The free memory changes all the time; following every change would
    /// replace the row, and swallow a click on its button.
    /// </summary>
    private string HowShort(Job[] jobs)
    {
        if (jobs.Length == 0)
        {
            return string.Empty;
        }

        freeMemory = Math.Abs(line.Memory.Free - freeMemory) < 0.7 ? freeMemory : line.Memory.Free;
        var most = jobs.Max(j => j.Memory);
        var needs = $"{(jobs.Length > 1 ? "They need up to" : "Needs")} {Words.Memory(most)}";
        return most > freeMemory
            ? $"{needs}, and {Words.Memory(freeMemory)} is free."
            : $"{needs}, which leaves you less than {Words.Memory(PcMemory.KeptFree)}.";
    }

    private WaitingJob Line(Job job, DateTimeOffset start, bool withShare) => new()
    {
        Id = job.Id,
        Name = job.Why,
        Share = withShare ? Words.Share(job) : string.Empty,
        Start = line.WaitsForUser(job) ? string.Empty : $"~{Words.Clock(start)}",
        Needs = Words.Span(job.Estimate),
        CanLet = line.CanLet(job),
    };

    private static string LetText(int asking, int all)
    {
        if (all == 1)
        {
            return "Let it run now";
        }

        return asking == all ? Text($"Let all {all} run now") : Text($"Let {asking} more run now");
    }

    private void Turn(string session)
    {
        if (!unfolded.Remove(session))
        {
            unfolded.Add(session);
        }

        PropertyChanged(this, Everything);
    }

    private static ProgramRow Row(ProgramUsage program) => new()
    {
        Name = program.Name,
        Usage = Text($"{program.UsagePercent:0}%"),
        Memory = Text($"{program.Memory / Gigabyte:0.0} GB"),
    };

    private static string Text(FormattableString text) => FormattableString.Invariant(text);

    private static string Duration(TimeSpan time) => time.TotalMinutes < 60 ? Text($"{Math.Floor(time.TotalMinutes):0} min") : Text($"{Math.Floor(time.TotalHours):0} h {time.Minutes} min");

    private string Moment(DateTimeOffset at)
    {
        var today = clock.GetLocalNow().Date;
        var time = at.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (at.Date == today)
        {
            return time;
        }

        return at.Date == today.AddDays(-1) ? $"yesterday {time}" : at.ToString("d MMM HH:mm", CultureInfo.InvariantCulture);
    }
}
