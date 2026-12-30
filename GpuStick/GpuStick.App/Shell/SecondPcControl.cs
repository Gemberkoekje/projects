namespace GpuStick.App.Shell;

/// <summary>
/// Keeps track of the second PC for the line: whether it is on, whether the user is using it, and what the tests there use.
/// Use it from the UI thread.
/// </summary>
/// <param name="control">The switch "I'm using the second PC".</param>
/// <param name="pc">The second PC, or a message when there is none.</param>
/// <param name="clock">Gives the time.</param>
internal sealed class SecondPcControl(SwitchControl control, Result<SecondPc> pc, TimeProvider clock)
{
    /// <summary>
    /// How long a test in line keeps counting on it after it stopped answering. Its connection can be gone for a minute or two,
    /// and that is no reason to bother the user.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(3);

    private readonly Dictionary<JobId, double> taken = [];

    /// <summary>Raised when it goes on or off, or when a test came back from it.</summary>
    public event EventHandler Changed = (_, _) => { };

    /// <summary>Whether there is a second PC.</summary>
    public bool IsSetUp => pc.IsValid;

    /// <summary>How it is.</summary>
    public SecondPcStatus Status { get; private set; } = SecondPcStatus.Unknown;

    /// <summary>When it stopped answering, if it did.</summary>
    public DateTimeOffset GoneAt { get; private set; } = DateTimeOffset.MinValue;

    /// <summary>The session whose test came back because it stopped answering, or an empty string. Until it answers again.</summary>
    public string CameBack { get; private set; } = string.Empty;

    /// <summary>How the line should see it now.</summary>
    public OtherPc Now
    {
        get
        {
            var isAnswering = Status.State == SecondPcState.On;
            var mayAnswer = isAnswering || Status.State == SecondPcState.None || clock.GetLocalNow() - GoneAt < Patience;
            return pc.IsValid && !control.Current.IsOn && mayAnswer
                ? new OtherPc { IsOpen = true, IsAnswering = isAnswering, Memory = Status.Memory with { Taken = taken }, TimesAsLong = pc.Value.TimesAsLong }
                : OtherPc.Closed;
        }
    }

    /// <summary>What a test there uses now.</summary>
    /// <param name="job">The test.</param>
    /// <returns>The memory in GB.</returns>
    public double TakenBy(JobId job) => taken.GetValueOrDefault(job);

    /// <summary>Takes over a new status.</summary>
    /// <param name="now">What the monitor found.</param>
    public void Show(SecondPcStatus now)
    {
        var before = Status;
        if (now.State == SecondPcState.On)
        {
            CameBack = string.Empty;
        }
        else if (before.State == SecondPcState.On)
        {
            GoneAt = clock.GetLocalNow();
        }

        // What it had last still counts for a while.
        Status = now.State == SecondPcState.On ? now : now with { Memory = before.Memory };
        if (now.State != before.State)
        {
            Changed(this, EventArgs.Empty);
        }
    }

    /// <summary>Takes note of what a test there uses.</summary>
    /// <param name="job">The test.</param>
    /// <param name="memory">The memory in GB.</param>
    public void Take(JobId job, double memory) => taken[job] = memory;

    /// <summary>Forgets a test that is done.</summary>
    /// <param name="job">The test.</param>
    public void Leave(JobId job) => taken.Remove(job);

    /// <summary>Takes note of a test that starts again on this PC. The window only says so when that PC is gone.</summary>
    /// <param name="job">The test.</param>
    public void Return(Job job) => CameBack = Status.State == SecondPcState.On ? CameBack : job.Who;
}
