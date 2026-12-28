namespace GpuStick.Cli;

/// <summary>
/// Ties the command and everything it starts to this process: when this process ends, however that happens,
/// Windows ends them too. So a stopped session never leaves work on the GPU. Windows keeps some programs out: those are
/// for <see cref="Strays" />.
/// </summary>
internal static partial class JobObject
{
    private const int BasicProcessIdList = 3;
    private const int ExtendedLimitInformation = 9;
    private const uint KillOnJobClose = 0x2000;
    private const int MostProcesses = 1024;

    private static nint job;

    /// <summary>Puts this process, and with that everything it starts from now on, in a job. Call it once.</summary>
    /// <returns>True when it worked.</returns>
    public static bool Enter()
    {
        job = CreateJobObject(0, 0);
        return job != 0
            && Limit(KillOnJobClose)
            && AssignProcessToJobObject(job, GetCurrentProcess());
    }

    /// <summary>
    /// Lets what the command left behind live on. Call it when the command ended by itself: .NET leaves build servers
    /// behind, and another session may be using them by now.
    /// </summary>
    public static void Release() => _ = Limit(0);

    /// <summary>Gives the processes in the job, this one included.</summary>
    /// <returns>Their ids; nothing before <see cref="Enter" />.</returns>
    public static IReadOnlyList<int> Processes()
    {
        if (job == 0)
        {
            // Windows would take this for a question about the job that we ourselves are in: that of the session.
            return [];
        }

        // Two 32-bit counts, then the ids at the size of a pointer.
        var size = 8 + (MostProcesses * nint.Size);
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (!QueryInformationJobObject(job, BasicProcessIdList, buffer, size, 0))
            {
                return [];
            }

            var count = Marshal.ReadInt32(buffer, 4);
            return [.. Enumerable.Range(0, count).Select(i => (int)Marshal.ReadIntPtr(buffer, 8 + (i * nint.Size)))];
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Gives the most memory that the processes in the job had together at any moment.</summary>
    /// <returns>The memory in GB; 0 when it isn't known.</returns>
    public static double MostMemory()
    {
        var limits = default(ExtendedLimits);
        return QueryInformationJobObject(job, ExtendedLimitInformation, ref limits, Marshal.SizeOf<ExtendedLimits>(), 0)
            ? limits.PeakMemory / (1024d * 1024 * 1024)
            : 0;
    }

    private static bool Limit(uint flags)
    {
        var limits = new ExtendedLimits { Flags = flags };
        return SetInformationJobObject(job, ExtendedLimitInformation, ref limits, Marshal.SizeOf<ExtendedLimits>());
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateJobObjectW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateJobObject(nint security, nint name);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(nint job, int kind, ref ExtendedLimits limits, int size);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(nint job, int kind, nint buffer, int size, nint used);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(nint job, int kind, ref ExtendedLimits limits, int size, nint used);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(nint job, nint process);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentProcess();

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION on 64-bit Windows; we only set the flags, and read PeakJobMemoryUsed.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct ExtendedLimits
    {
        [FieldOffset(16)]
        public uint Flags;

        [FieldOffset(136)]
        public ulong PeakMemory;
    }
}
