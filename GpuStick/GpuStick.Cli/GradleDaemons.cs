namespace GpuStick.Cli;

/// <summary>
/// Finds the Gradle daemon that works for a command. Gradle keeps it running between builds, so it is often older than the
/// job, and nothing says who it works for, except that the command has a connection with it. It is the daemon that starts
/// the tests, so without it nearly all memory of a test would be missed.
/// </summary>
/// <remarks>
/// Only for Gradle: a daemon does one build at a time. Counting everything a command talks to would also count databases and
/// browsers.
/// </remarks>
internal static partial class GradleDaemons
{
    private const string MainClass = "org.gradle.launcher.daemon.bootstrap.GradleDaemon";

    private const uint QueryLimitedInformation = 0x1000;
    private const int CommandLineInformation = 60;
    private const int InsufficientBuffer = 122;
    private const int InternetVersion4 = 2;
    private const int ConnectionsWithOwner = 4;

    /// <summary>The longest command line that Windows allows, in bytes, and the header before it.</summary>
    private const int LongestCommandLine = (64 * 1024) + 16;

    /// <summary>Finds them.</summary>
    /// <param name="processes">The processes of the command.</param>
    /// <returns>The ids of the daemons that they have a connection with, without those that are in <paramref name="processes" />.</returns>
    public static IReadOnlyList<int> Of(IReadOnlySet<int> processes)
    {
        var connections = Connections();
        var others = connections.ToLookup(c => (c.LocalAddress, c.LocalPort, c.RemoteAddress, c.RemotePort), c => c.Owner);
        return
        [
            .. connections
                .Where(c => processes.Contains(c.Owner))
                .SelectMany(c => others[(c.RemoteAddress, c.RemotePort, c.LocalAddress, c.LocalPort)])
                .Distinct()
                .Where(id => !processes.Contains(id) && CommandLine(id).Contains(MainClass, StringComparison.Ordinal)),
        ];
    }

    private static Connection[] Connections()
    {
        var size = 0;
        _ = GetExtendedTcpTable([], ref size, false, InternetVersion4, ConnectionsWithOwner, 0);
        while (true)
        {
            // Some room to spare, for connections that are made in between.
            size += 4096;
            var table = new byte[size];
            var result = GetExtendedTcpTable(table, ref size, false, InternetVersion4, ConnectionsWithOwner, 0);
            if (result == 0)
            {
                return MemoryMarshal.Cast<byte, Connection>(table.AsSpan(sizeof(int)))[..BitConverter.ToInt32(table)].ToArray();
            }

            if (result != InsufficientBuffer)
            {
                return [];
            }
        }
    }

    /// <summary>The command line of a process. Empty when it is gone, or isn't ours to ask about.</summary>
    private static string CommandLine(int id)
    {
        var process = OpenProcess(QueryLimitedInformation, false, id);
        if (process == 0)
        {
            return string.Empty;
        }

        var text = Marshal.AllocHGlobal(LongestCommandLine);
        try
        {
            // Windows gives a UNICODE_STRING: the length in bytes, and at 8 bytes a pointer to the text behind it.
            return NtQueryInformationProcess(process, CommandLineInformation, text, LongestCommandLine, out _) == 0
                ? Marshal.PtrToStringUni(Marshal.ReadIntPtr(text, 8), (ushort)Marshal.ReadInt16(text) / sizeof(char))
                : string.Empty;
        }
        finally
        {
            Marshal.FreeHGlobal(text);
            _ = CloseHandle(process);
        }
    }

    [LibraryImport("iphlpapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetExtendedTcpTable(Span<byte> table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool sorted, int family, int kind, int reserved);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryInformationProcess(nint process, int kind, nint information, int size, out int used);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    /// <summary>MIB_TCPROW_OWNER_PID.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Connection
    {
        public readonly uint State;
        public readonly uint LocalAddress;
        public readonly uint LocalPort;
        public readonly uint RemoteAddress;
        public readonly uint RemotePort;
        public readonly int Owner;
    }
}
