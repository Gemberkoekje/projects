using System.ComponentModel;

namespace GpuStick.Cli;

/// <summary>
/// Starts a program that lives on when the ssh connection ends. The ssh server puts everything a session starts in a job that
/// ends with the session, but it lets programs leave that job.
/// </summary>
internal static partial class Detached
{
    private const uint LeaveJob = 0x01000000;
    private const uint NoWindow = 0x08000000;
    private const uint OwnGroup = 0x00000200;

    /// <summary>Starts this program again, apart from the connection. It gets none of our handles, or ssh would wait for it.</summary>
    /// <param name="arguments">Its arguments. They may not have spaces or quotes.</param>
    /// <exception cref="Win32Exception">When Windows can't start it.</exception>
    public static void Start(string arguments)
    {
        // Windows may write in the command line, so it can't be a constant.
        var command = $"\"{Environment.ProcessPath}\" {arguments}\0".ToCharArray();
        var startup = new StartupInfo { Size = (uint)Marshal.SizeOf<StartupInfo>() };
        if (!CreateProcess(0, ref command[0], 0, 0, false, LeaveJob | NoWindow | OwnGroup, 0, 0, ref startup, out var process))
        {
            throw new Win32Exception();
        }

        _ = CloseHandle(process.Process);
        _ = CloseHandle(process.Thread);
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateProcessW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcess(nint program, ref char command, nint processSecurity, nint threadSecurity, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint flags, nint environment, nint folder, ref StartupInfo startup, out ProcessInformation process);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    /// <summary>STARTUPINFOW on 64-bit Windows; we only set its size.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 104)]
    private struct StartupInfo
    {
        [FieldOffset(0)]
        public uint Size;
    }

    /// <summary>PROCESS_INFORMATION on 64-bit Windows.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct ProcessInformation
    {
        [FieldOffset(0)]
        public nint Process;

        [FieldOffset(8)]
        public nint Thread;
    }
}
