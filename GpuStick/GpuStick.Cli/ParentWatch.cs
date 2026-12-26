using System.Diagnostics;

namespace GpuStick.Cli;

/// <summary>
/// Ends this process when the shell that started it ends. Stopping a background command in Claude can end the
/// shell and leave the rest running; this makes sure the GPU comes free.
/// </summary>
internal static partial class ParentWatch
{
    private const uint Synchronize = 0x00100000;

    private static readonly HashSet<string> Shells = new(StringComparer.OrdinalIgnoreCase) { "bash", "sh", "zsh", "pwsh", "powershell", "cmd", "timeout", "env" };

    /// <summary>
    /// Watches the shells above this process: its parent, the parent of that, and so on, up to the first program
    /// that isn't a shell. That one is the app the session lives in, which may restart without stopping its commands.
    /// </summary>
    /// <param name="ended">Called on a background thread when one of them ends.</param>
    public static void Start(Action ended)
    {
        var id = ShellAbove(Environment.ProcessId);
        while (id != 0)
        {
            var shell = OpenProcess(Synchronize, false, id);
            if (shell != 0)
            {
                new Thread(() => Wait(shell, ended)) { IsBackground = true, Name = "Parent watch" }.Start();
            }

            id = ShellAbove(id);
        }
    }

    private static void Wait(nint shell, Action ended)
    {
        if (WaitForSingleObject(shell, uint.MaxValue) == 0)
        {
            ended();
        }
    }

    /// <summary>Gives the id of the shell that started a process, or 0 when it isn't a shell or has ended.</summary>
    private static int ShellAbove(int id)
    {
        try
        {
            using var child = Process.GetProcessById(id);
            var info = default(BasicInformation);
            if (NtQueryInformationProcess(child.Handle, 0, ref info, Marshal.SizeOf<BasicInformation>(), 0) != 0)
            {
                return 0;
            }

            using var parent = Process.GetProcessById((int)info.ParentId);

            // Windows reuses ids: a "parent" younger than its child is somebody else.
            return Shells.Contains(parent.ProcessName) && parent.StartTime <= child.StartTime ? parent.Id : 0;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return 0;
        }
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryInformationProcess(nint process, int kind, ref BasicInformation info, int size, nint used);

    /// <summary>PROCESS_BASIC_INFORMATION on 64-bit Windows.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 48)]
    private struct BasicInformation
    {
        [FieldOffset(40)]
        public nint ParentId;
    }
}
