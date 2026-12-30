using System.ComponentModel;

namespace GpuStick.App;

/// <summary>What the window shows about the second PC. Use it from the UI thread.</summary>
internal sealed class SecondPcModel : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs Everything = new(string.Empty);

    private readonly SwitchControl control;
    private readonly TimeProvider clock;
    private readonly string settingsProblem;
    private SecondPcStatus status = SecondPcStatus.Unknown;

    /// <summary>Initializes a new instance of the <see cref="SecondPcModel" /> class.</summary>
    /// <param name="control">The switch "I'm using the second PC".</param>
    /// <param name="isSetUp">Whether there is a second PC.</param>
    /// <param name="settingsProblem">Why its settings can't be read, or an empty string.</param>
    /// <param name="clock">Gives the time.</param>
    public SecondPcModel(SwitchControl control, bool isSetUp, string settingsProblem, TimeProvider clock)
    {
        this.control = control;
        this.settingsProblem = settingsProblem;
        this.clock = clock;
        IsSetUp = isSetUp;
        control.Changed += (_, _) => PropertyChanged(this, Everything);
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler PropertyChanged = (_, _) => { };

    /// <summary>Whether there is a second PC. Without one, the window doesn't mention it.</summary>
    public bool IsSetUp { get; }

    /// <summary>The switch. Setting it moves and saves it.</summary>
    public bool IsOn
    {
        get => control.Current.IsOn;
        set => control.Turn(value);
    }

    /// <summary>The line under the switch: what it means right now.</summary>
    public string SwitchText => status.Describe(control.Current, clock.GetLocalNow());

    /// <summary>Whether we know its memory: only while it is on.</summary>
    public bool HasMemory => status.State == SecondPcState.On;

    /// <summary>The share of its memory in use, 0 to 100.</summary>
    public double MemoryUsed => HasMemory ? 100 * status.Memory.Used / status.Memory.Total : 0;

    /// <summary>Its memory in use as text, such as "6 of 16 GB".</summary>
    public string MemoryText => HasMemory ? string.Create(CultureInfo.InvariantCulture, $"{status.Memory.Used:0} of {status.Memory.Total:0} GB") : string.Empty;

    /// <summary>What is wrong, or an empty string.</summary>
    public string Problem => settingsProblem.Length > 0 ? settingsProblem : control.Problem;

    /// <summary>Takes over a new status.</summary>
    /// <param name="now">What the monitor found.</param>
    public void Show(SecondPcStatus now)
    {
        status = now;
        PropertyChanged(this, Everything);
    }
}
