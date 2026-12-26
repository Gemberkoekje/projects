namespace GpuStick.App.Shell;

/// <summary>
/// "Did you forget the switch?": holds the question, and the programs the user answered "Not me" for.
/// Use it from the UI thread.
/// </summary>
internal sealed class ReminderControl
{
    private readonly SwitchControl control;
    private readonly NotMeStore store;
    private readonly TimeProvider clock;
    private readonly List<string> notMe;

    public ReminderControl(SwitchControl control, NotMeStore store, TimeProvider clock)
    {
        this.control = control;
        this.store = store;
        this.clock = clock;
        notMe = [.. store.Load()];
        control.Changed += (_, _) => Ask(Reminder.None);
    }

    /// <summary>Raised when the question has come, changed or gone.</summary>
    public event EventHandler Changed = (_, _) => { };

    /// <summary>What to ask now.</summary>
    public Reminder Current { get; private set; } = Reminder.None;

    /// <summary>The programs the app doesn't ask about.</summary>
    public IReadOnlyList<string> NotMe => notMe;

    /// <summary>Why the last answer could not be saved, or an empty string.</summary>
    public string Problem { get; private set; } = string.Empty;

    /// <summary>Takes over a new measurement.</summary>
    /// <param name="averages">The average usage per program, busiest first.</param>
    public void Update(IReadOnlyList<ProgramUsage> averages)
    {
        // The measurement comes from another thread, so the switch may have been turned on in between.
        if (!control.Current.IsOn)
        {
            Ask(Current.Next(averages, notMe, clock.GetLocalNow() - GpuMonitor.HeavySpan));
        }
    }

    /// <summary>The answer "Turn it on".</summary>
    public void TurnOn() => control.Turn(true);

    /// <summary>The answer "Not me": never asks about this program again.</summary>
    public void AnswerNotMe()
    {
        if (Current.IsNeeded)
        {
            notMe.Add(Current.Program);
            Save();
            Ask(Reminder.None);
        }
    }

    /// <summary>Takes back "Not me" for a program.</summary>
    /// <param name="program">The name of the program.</param>
    public void AskAgain(string program)
    {
        notMe.Remove(program);
        Save();
        Changed(this, EventArgs.Empty);
    }

    private void Ask(Reminder reminder)
    {
        if (reminder != Current)
        {
            Current = reminder;
            Changed(this, EventArgs.Empty);
        }
    }

    private void Save() => Problem = string.Join(' ', store.Save(notMe).Messages.Select(m => m.Message));
}
