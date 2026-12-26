namespace GpuStick.App.Shell;

/// <summary>Holds the switch while the app runs, and saves every change. Use it from the UI thread.</summary>
internal sealed class SwitchControl
{
    private readonly SwitchStore store;
    private readonly TimeProvider clock;

    public SwitchControl(SwitchStore store, TimeProvider clock)
    {
        this.store = store;
        this.clock = clock;
        Current = store.Load(clock.GetLocalNow());
    }

    /// <summary>Raised when the switch has moved.</summary>
    public event EventHandler Changed = (_, _) => { };

    /// <summary>The switch as it is now.</summary>
    public GpuSwitch Current { get; private set; }

    /// <summary>Why the last change could not be saved, or an empty string.</summary>
    public string Problem { get; private set; } = string.Empty;

    /// <summary>Moves the switch and saves it.</summary>
    /// <param name="on">The wanted position.</param>
    public void Turn(bool on)
    {
        var next = Current.Turn(on, clock.GetLocalNow());
        if (next == Current)
        {
            return;
        }

        Current = next;
        Problem = string.Join(' ', store.Save(next).Messages.Select(m => m.Message));
        Changed(this, EventArgs.Empty);
    }
}
