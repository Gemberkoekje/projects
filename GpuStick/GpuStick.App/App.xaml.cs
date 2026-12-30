using System.Windows;

namespace GpuStick.App;

/// <summary>Puts the app together: this is the only place that creates the parts.</summary>
public sealed partial class App : System.Windows.Application, IDisposable
{
    private readonly SingleInstance instance = new();
    private readonly List<IDisposable> parts = [];

    /// <inheritdoc />
    public void Dispose()
    {
        parts.ForEach(p => p.Dispose());
        parts.Clear();
        instance.Dispose();
    }

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains(Commands.Exit) || !instance.IsFirst)
        {
            HandOver(e.Args);
            Shutdown();
            return;
        }

        var clock = TimeProvider.System;
        var control = new SwitchControl(new SwitchStore(AppFolder.Home), clock);
        var reminder = new ReminderControl(control, new NotMeStore(AppFolder.Home), clock);
        var log = new JobLog(AppFolder.Home, clock);
        var secondStore = new SecondPcStore(AppFolder.SecondPc);
        var secondPc = secondStore.Load();
        var secondProblem = secondStore.Exists ? string.Join(' ', secondPc.Messages.Select(m => m.Message)) : string.Empty;
        var secondSwitch = new SwitchControl(new SwitchStore(AppFolder.SecondPc), clock);
        var second = new SecondPcControl(secondSwitch, secondPc, clock);
        var line = new LineControl(control, reminder, second, log, clock);
        var watch = new WatchControl(line, control, log, clock);
        var model = new MainModel(control, reminder, line, new SecondPcModel(secondSwitch, second, line, secondProblem, clock), clock);
        var window = new MainWindow { DataContext = model };
        var monitor = new GpuMonitor(clock, status => Dispatcher.BeginInvoke(() => Show(status)), averages => Dispatcher.BeginInvoke(() => reminder.Update(averages)))
        {
            Guarding = !control.Current.IsOn,
        };
        var server = new LineServer(line, watch, () => $"{line.Describe()}\n{Describe(monitor.Latest)}");
        parts.Add(server);
        parts.Add(line);
        parts.Add(watch);
        parts.Add(monitor);
        parts.Add(new TrayIcon(control, reminder, line, window, () => Shutdown()));
        line.Changed += (_, _) => monitor.Sessions = line.Processes;
        window.IsVisibleChanged += (_, _) => monitor.Watched = window.IsVisible;
        secondSwitch.Changed += (_, _) => line.Move();
        control.Changed += (_, _) => monitor.Guarding = !control.Current.IsOn;
        instance.Listen(() => Dispatcher.BeginInvoke(window.Open), () => Dispatcher.BeginInvoke(() => Shutdown()));

        AutoStart.Apply();
        CrashWith(monitor.Run());
        CrashWith(server.Run());
        CrashWith(line.Settle());
        CrashWith(line.Run());
        CrashWith(watch.Run());
        if (secondPc.IsValid)
        {
            var secondMonitor = new SecondPcMonitor(secondPc.Value, secondStore.KnownHosts, clock, status => Dispatcher.BeginInvoke(() => second.Show(status)));
            parts.Add(secondMonitor);
            CrashWith(secondMonitor.Run());
        }

        if (!e.Args.Contains(Commands.InTray))
        {
            window.Open();
        }

        void Show(GpuStatus status)
        {
            line.Measure();
            model.Show(status);
        }
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        Dispose();
        base.OnExit(e);
    }

    private void HandOver(string[] args)
    {
        if (instance.IsFirst)
        {
            return;
        }

        if (args.Contains(Commands.Exit))
        {
            instance.AskToExit();
        }
        else if (!args.Contains(Commands.InTray))
        {
            instance.AskToShow();
        }
    }

    private static string Describe(IReadOnlyList<GpuReading> readings) => readings.Count == 0
        ? "GPU: can't be read now."
        : string.Create(CultureInfo.InvariantCulture, $"GPU: {readings[0].UsagePercent:0}% used, {readings[0].MemoryUsed / (1 << 30):0.0} of {readings[0].MemoryTotal / (1 << 30):0.0} GB memory, {readings[0].TemperatureCelsius:0} °C.");

    private static void Fail(Task failed) => throw new InvalidOperationException("A part of GPU Stick stopped.", failed.Exception);

    /// <summary>
    /// Crashes the app when a part that should always run fails in a way we didn't expect. That lands in the Windows
    /// event log, and is better than a window that shows old numbers or a line that doesn't move.
    /// </summary>
    private void CrashWith(Task part)
        => part.ContinueWith(t => Dispatcher.BeginInvoke(() => Fail(t)), CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
}
