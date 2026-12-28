namespace GpuStick.Cli;

/// <summary>
/// Finds the programs of the command that Windows keeps out of the <see cref="JobObject" />: apps from the Microsoft
/// Store, such as its Python, and everything those start. They have to be found by who started whom.
/// Can be used from several threads.
/// </summary>
internal sealed partial class Strays
{
    private const uint AllProcesses = 2;
    private const uint Terminate = 0x0001;
    private const uint QueryLimitedInformation = 0x1000;

    private readonly Lock busy = new();

    /// <summary>The ones found before, with when they started: a stray whose parent has ended is still ours.</summary>
    private readonly Dictionary<int, long> found = [];

    /// <summary>The most memory they had together, in GB.</summary>
    public double MostMemory { get; private set; }

    /// <summary>Looks for them. Also keeps track of <see cref="MostMemory" />, so call it regularly.</summary>
    /// <param name="inJob">The processes in the job.</param>
    /// <returns>Their ids.</returns>
    public IReadOnlyList<int> Look(IReadOnlyList<int> inJob)
    {
        lock (busy)
        {
            var children = Snapshot().ToLookup(p => p.ParentId, p => p.Id);
            var ours = inJob.Append(Environment.ProcessId).ToHashSet();
            var strays = found.Where(p => Ask(p.Key, StartOf) == p.Value).ToDictionary();
            var next = new Queue<int>(ours.Concat(strays.Keys));
            while (next.TryDequeue(out var parent))
            {
                var parentStart = Ask(parent, StartOf);
                foreach (var child in children[parent].Where(c => !ours.Contains(c) && !strays.ContainsKey(c)))
                {
                    // Windows reuses ids: a "child" older than its parent is somebody else.
                    var start = Ask(child, StartOf);
                    if (parentStart > 0 && start >= parentStart)
                    {
                        strays.Add(child, start);
                        next.Enqueue(child);
                    }
                }
            }

            found.Clear();
            foreach (var (id, start) in strays)
            {
                found.Add(id, start);
            }

            MostMemory = Math.Max(MostMemory, strays.Keys.Sum(id => Ask(id, MostMemoryOf)) / (1024d * 1024 * 1024));
            return [.. strays.Keys];
        }
    }

    /// <summary>Ends them. The ones in the job end by themselves when this process does.</summary>
    /// <param name="inJob">The processes in the job.</param>
    public void End(IReadOnlyList<int> inJob)
    {
        foreach (var id in Look(inJob))
        {
            var process = OpenProcess(Terminate, false, id);
            _ = TerminateProcess(process, 1);
            _ = CloseHandle(process);
        }
    }

    private static List<(int Id, int ParentId)> Snapshot()
    {
        var all = new List<(int Id, int ParentId)>();
        var snapshot = CreateToolhelp32Snapshot(AllProcesses, 0);
        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        for (var more = Process32First(snapshot, ref entry); more; more = Process32Next(snapshot, ref entry))
        {
            all.Add((entry.Id, entry.ParentId));
        }

        _ = CloseHandle(snapshot);
        return all;
    }

    /// <summary>Asks something about a process. Gives 0 when it is gone, or isn't ours to ask about.</summary>
    private static long Ask(int id, Func<nint, long> question)
    {
        var process = OpenProcess(QueryLimitedInformation, false, id);
        if (process == 0)
        {
            return 0;
        }

        try
        {
            return question(process);
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private static long StartOf(nint process) => GetProcessTimes(process, out var start, out _, out _, out _) ? start : 0;

    private static long MostMemoryOf(nint process)
    {
        var counters = new ProcessCounters { Size = (uint)Marshal.SizeOf<ProcessCounters>() };
        return GetProcessMemoryInfo(process, ref counters, counters.Size) ? counters.PeakPagefileUsage : 0;
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateToolhelp32Snapshot(uint what, int process);

    [LibraryImport("kernel32.dll", EntryPoint = "Process32FirstW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32First(nint snapshot, ref ProcessEntry entry);

    [LibraryImport("kernel32.dll", EntryPoint = "Process32NextW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32Next(nint snapshot, ref ProcessEntry entry);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateProcess(nint process, uint exitCode);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessTimes(nint process, out long start, out long end, out long kernel, out long user);

    [LibraryImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessMemoryInfo(nint process, ref ProcessCounters counters, uint size);

    /// <summary>PROCESSENTRY32W on 64-bit Windows; we only read the ids.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 568)]
    private struct ProcessEntry
    {
        [FieldOffset(0)]
        public uint Size;

        [FieldOffset(8)]
        public int Id;

        [FieldOffset(32)]
        public int ParentId;
    }

    /// <summary>PROCESS_MEMORY_COUNTERS on 64-bit Windows; we only read the most memory it asked for.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct ProcessCounters
    {
        [FieldOffset(0)]
        public uint Size;

        [FieldOffset(64)]
        public long PeakPagefileUsage;
    }
}
