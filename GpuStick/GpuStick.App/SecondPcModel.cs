using System.ComponentModel;

namespace GpuStick.App;

/// <summary>What the window shows about the second PC. Use it from the UI thread.</summary>
internal sealed class SecondPcModel : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs Everything = new(string.Empty);

    private readonly SwitchControl control;
    private readonly SecondPcControl second;
    private readonly LineControl line;
    private readonly TimeProvider clock;
    private readonly string settingsProblem;
    private IReadOnlyList<HolderRow> tests = [];

    /// <summary>Initializes a new instance of the <see cref="SecondPcModel" /> class.</summary>
    /// <param name="control">The switch "I'm using the second PC".</param>
    /// <param name="second">How that PC is.</param>
    /// <param name="line">The line, which knows the tests there.</param>
    /// <param name="settingsProblem">Why its settings can't be read, or an empty string.</param>
    /// <param name="clock">Gives the time.</param>
    public SecondPcModel(SwitchControl control, SecondPcControl second, LineControl line, string settingsProblem, TimeProvider clock)
    {
        this.control = control;
        this.second = second;
        this.line = line;
        this.settingsProblem = settingsProblem;
        this.clock = clock;
        line.Changed += (_, _) => Refresh();
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler PropertyChanged = (_, _) => { };

    /// <summary>Whether there is a second PC. Without one, the window doesn't mention it.</summary>
    public bool IsSetUp => second.IsSetUp;

    /// <summary>The switch. Setting it moves and saves it.</summary>
    public bool IsOn
    {
        get => control.Current.IsOn;
        set => control.Turn(value);
    }

    /// <summary>The line under the switch: what it means right now.</summary>
    public string SwitchText => second.Status.Describe(control.Current, line.There, clock.GetLocalNow());

    /// <summary>Whether we know its memory: only while it is on.</summary>
    public bool HasMemory => second.Status.State == SecondPcState.On;

    /// <summary>The share of its memory in use, 0 to 100.</summary>
    public double MemoryUsed => HasMemory ? 100 * second.Status.Memory.Used / second.Status.Memory.Total : 0;

    /// <summary>Its memory in use as text, such as "6 of 16 GB".</summary>
    public string MemoryText => HasMemory ? string.Create(CultureInfo.InvariantCulture, $"{second.Status.Memory.Used:0} of {second.Status.Memory.Total:0} GB") : string.Empty;

    /// <summary>The tests that run there.</summary>
    public IReadOnlyList<HolderRow> Tests
    {
        get
        {
            HolderRow[] now = [.. line.There.Select(j => HolderRow.Session(j, Words.Memory(second.TakenBy(j.Id)), control.Current, clock.GetLocalNow()))];
            return tests = tests.SequenceEqual(now) ? tests : now;
        }
    }

    /// <summary>When it stopped answering during a test.</summary>
    public string CameBackTitle => $"It stopped answering at {Words.Clock(second.GoneAt)}";

    /// <summary>Whose test starts again on this PC, or an empty string.</summary>
    public string CameBack => second.CameBack.Length > 0 ? $"{second.CameBack}'s test starts again on this PC." : string.Empty;

    /// <summary>What is wrong, or an empty string.</summary>
    public string Problem => settingsProblem.Length > 0 ? settingsProblem : control.Problem;

    /// <summary>Shows how it is now.</summary>
    public void Refresh() => PropertyChanged(this, Everything);
}
