using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace GpuStick.Cli;

/// <summary>
/// Runs a test on the second PC, without a connection to the other one. It keeps this PC awake, and ends the test and
/// everything it started when that is done, when the session stops it, or when nobody has asked about it for a while.
/// </summary>
internal static partial class ThereHost
{
    private const int StandardOutput = -11;
    private const int StandardError = -12;
    private const uint StayAwake = 0x80000001;

    /// <summary>
    /// How long a test goes on when nobody asks about it. Longer than gpu on the other side keeps trying, or that would find
    /// a test that has just stopped.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(4);

    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);

    /// <summary>Runs it.</summary>
    /// <param name="id">The job.</param>
    /// <returns>The exit code. Nobody looks at it.</returns>
    public static int Run(JobId id)
    {
        var job = new ThereJob(ThereFolders.Job(id));
        var task = job.Task();
        using var inUse = ThereFolders.Hold(ThereFolders.InUse(task.Folder));
        using var running = job.Hold();
        new Thread(KeepAwake) { IsBackground = true, Name = "Keep awake" }.Start();
        new Thread(ThereFolders.Clean) { IsBackground = true, Name = "Clean" }.Start();

        if (!JobObject.Enter())
        {
            job.Finish(new ThereResult { ExitCode = ExitCodes.NotFound, MostMemory = 0, Problem = "Windows doesn't let gpu keep hold of the test there." });
            return 1;
        }

        // The test writes to these files itself, just as it would without us. So its output keeps its order.
        using var output = Create(job.Output);
        using var errors = Create(job.Errors);
        _ = SetStdHandle(StandardOutput, output);
        _ = SetStdHandle(StandardError, task.IsMerged ? output : errors);
        Environment.CurrentDirectory = task.Folder;
        foreach (var (name, value) in task.Variables)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        using var process = new Process();
        if (!Launcher.Start(process, task.Command, hasInput: false))
        {
            job.Finish(new ThereResult { ExitCode = ExitCodes.NotFound, MostMemory = 0, Problem = $"It has no program {task.Command[0]}." });
            return 1;
        }

        process.StandardInput.Close();
        while (!process.WaitForExit(Pace))
        {
            job.Memory = JobObject.Processes().Sum(MemoryOf) / (1024d * 1024 * 1024);
            if (job.MustStop || job.Silence > Patience)
            {
                // Everything in the job ends with us.
                return 1;
            }
        }

        job.Finish(new ThereResult { ExitCode = process.ExitCode, MostMemory = JobObject.MostMemory(), Problem = string.Empty });
        return 0;
    }

    /// <summary>Windows forgets this when the thread that asked for it ends.</summary>
    private static void KeepAwake()
    {
        _ = SetThreadExecutionState(StayAwake);
        Thread.Sleep(Timeout.Infinite);
    }

    private static SafeFileHandle Create(string path)
        => File.OpenHandle(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete | FileShare.Inheritable);

    private static long MemoryOf(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return process.WorkingSet64;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // It has just ended.
            return 0;
        }
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetStdHandle(int which, SafeFileHandle handle);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint SetThreadExecutionState(uint state);
}
