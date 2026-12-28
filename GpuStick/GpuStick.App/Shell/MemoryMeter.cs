using System.ComponentModel;

namespace GpuStick.App.Shell;

/// <summary>Measures the memory of the PC, and what the jobs use of it.</summary>
internal static partial class MemoryMeter
{
    private const double Gigabyte = 1024 * 1024 * 1024;
    private const uint QueryLimitedInformation = 0x1000;

    /// <summary>Measures it now. Takes well under a millisecond per job.</summary>
    /// <param name="jobs">The processes of each running job, in the order in which they started.</param>
    /// <returns>The memory.</returns>
    /// <exception cref="Win32Exception">When Windows doesn't say how much memory there is.</exception>
    public static PcMemory Read(IReadOnlyDictionary<JobId, IReadOnlyList<int>> jobs)
    {
        // The jobs first. If one grows in between, it then counts twice for a moment, and not as free.
        // Two jobs can both have the same Gradle daemon. That counts once, for the one that started last.
        var counted = new HashSet<int>();
        var taken = jobs.Reverse().ToDictionary(j => j.Key, j => j.Value.Where(counted.Add).Sum(Taken) / Gigabyte);
        var status = new MemoryStatus { Size = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
        {
            throw new Win32Exception();
        }

        return new PcMemory { Total = status.Total / Gigabyte, Free = status.Available / Gigabyte, Taken = taken };
    }

    /// <summary>What a process has in memory, in bytes. 0 when it is gone.</summary>
    private static double Taken(int id)
    {
        var process = OpenProcess(QueryLimitedInformation, false, id);
        if (process == 0)
        {
            return 0;
        }

        try
        {
            var counters = new ProcessCounters { Size = (uint)Marshal.SizeOf<ProcessCounters>() };
            return GetProcessMemoryInfo(process, ref counters, counters.Size) ? counters.WorkingSet : 0;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessMemoryInfo(nint process, ref ProcessCounters counters, uint size);

    /// <summary>MEMORYSTATUSEX; we only read the physical memory.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct MemoryStatus
    {
        [FieldOffset(0)]
        public uint Size;

        [FieldOffset(8)]
        public ulong Total;

        [FieldOffset(16)]
        public ulong Available;
    }

    /// <summary>PROCESS_MEMORY_COUNTERS on 64-bit Windows; we only read the working set.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct ProcessCounters
    {
        [FieldOffset(0)]
        public uint Size;

        [FieldOffset(16)]
        public ulong WorkingSet;
    }
}
