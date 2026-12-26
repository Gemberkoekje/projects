using System.Security.Cryptography;
using System.Text;

namespace GpuStick.App.Shell;

/// <summary>
/// Lets one app run per folder. A second start hands its request (show the window, or close) to the first one.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex mutex;
    private readonly EventWaitHandle show;
    private readonly EventWaitHandle exit;
    private readonly List<RegisteredWaitHandle> waits = [];

    public SingleInstance()
    {
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AppFolder.Home.ToUpperInvariant())))[..16];
        mutex = new Mutex(true, $@"Local\GpuStick-{id}", out var first);
        show = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\GpuStick-{id}-show");
        exit = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\GpuStick-{id}-exit");
        IsFirst = first;
    }

    /// <summary>Whether no other app was running.</summary>
    public bool IsFirst { get; }

    /// <summary>Asks the first app to show its window.</summary>
    public void AskToShow() => show.Set();

    /// <summary>Asks the first app to close.</summary>
    public void AskToExit() => exit.Set();

    /// <summary>Listens for requests of later starts.</summary>
    /// <param name="onShow">Called on a pool thread when the window should show.</param>
    /// <param name="onExit">Called on a pool thread when the app should close.</param>
    public void Listen(Action onShow, Action onExit)
    {
        waits.Add(ThreadPool.RegisterWaitForSingleObject(show, (_, _) => onShow(), null, Timeout.Infinite, executeOnlyOnce: false));
        waits.Add(ThreadPool.RegisterWaitForSingleObject(exit, (_, _) => onExit(), null, Timeout.Infinite, executeOnlyOnce: false));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        waits.ForEach(w => w.Unregister(null));
        show.Dispose();
        exit.Dispose();
        mutex.Dispose();
    }
}
