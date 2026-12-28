namespace GpuStick.Cli;

/// <summary>
/// Finds the programs of the command that Windows keeps out of the <see cref="JobObject" />: apps from the Microsoft
/// Store, such as its Python, and everything those start. They have to be found by who started whom.
/// Also finds the processes that work for the command but aren't its own: see <see cref="GradleDaemons" />.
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
    /// <param name="since">When the job started.</param>
    /// <returns>Their ids, and those of the Gradle daemon that works for the job, with everything it has started.</returns>
    public IReadOnlyList<int> Look(IReadOnlyList<int> inJob, DateTimeOffset since)
    {
        lock (busy)
        {
            var children = Snapshot();
            var known = Known(inJob);
            Find(known, children);

            var daemons = GradleDaemons.Of(known).ToDictionary(id => id, id => Ask(id, StartOf));
            known.UnionWith(daemons.Keys);
            var borrowed = daemons.Concat(Below(daemons.Keys, known, children)).ToList();

            // What is older than the job may have used its most for another one, so of that we only know what it uses now.
            var start = since.ToFileTime();
            var memory = found.Keys.Sum(id => Ask(id, MostMemoryOf)) + borrowed.Sum(p => Ask(p.Key, p.Value < start ? MemoryOf : MostMemoryOf));
            MostMemory = Math.Max(MostMemory, memory / (1024d * 1024 * 1024));
            return [.. found.Keys, .. borrowed.Select(p => p.Key)];
        }
    }

    /// <summary>
    /// Ends them. The ones in the job end by themselves when this process does. A Gradle daemon isn't ours to end: it stops the
    /// build, and the tests with it, when the command that asked for it is gone.
    /// </summary>
    /// <param name="inJob">The processes in the job.</param>
    public void End(IReadOnlyList<int> inJob)
    {
        lock (busy)
        {
            Find(Known(inJob), Snapshot());
            foreach (var id in found.Keys)
            {
                var process = OpenProcess(Terminate, false, id);
                _ = TerminateProcess(process, 1);
                _ = CloseHandle(process);
            }
        }
    }

    /// <summary>The processes in the job, and the strays that were found before and still run.</summary>
    private HashSet<int> Known(IReadOnlyList<int> inJob)
    {
        foreach (var gone in found.Where(p => Ask(p.Key, StartOf) != p.Value).Select(p => p.Key).ToList())
        {
            _ = found.Remove(gone);
        }

        return [.. inJob, Environment.ProcessId, .. found.Keys];
    }

    /// <summary>Adds the new strays to <see cref="found" /> and to the known processes.</summary>
    private void Find(HashSet<int> known, ILookup<int, int> children)
    {
        foreach (var (id, start) in Below([.. known], known, children))
        {
            found[id] = start;
        }
    }

    /// <summary>Everything that some processes have started, and what that has started, with when.</summary>
    /// <param name="parents">The processes.</param>
    /// <param name="known">The ones to skip. The new ones are added.</param>
    /// <param name="children">All processes, by who started them.</param>
    private static Dictionary<int, long> Below(IReadOnlyCollection<int> parents, HashSet<int> known, ILookup<int, int> children)
    {
        var below = new Dictionary<int, long>();
        var next = new Queue<int>(parents);
        while (next.TryDequeue(out var parent))
        {
            var parentStart = Ask(parent, StartOf);
            foreach (var child in children[parent].Where(c => !known.Contains(c)))
            {
                // Windows reuses ids: a "child" older than its parent is somebody else.
                var start = Ask(child, StartOf);
                if (parentStart > 0 && start >= parentStart)
                {
                    _ = known.Add(child);
                    below.Add(child, start);
                    next.Enqueue(child);
                }
            }
        }

        return below;
    }

    /// <summary>All processes, by who started them.</summary>
    private static ILookup<int, int> Snapshot()
    {
        var all = new List<(int Id, int ParentId)>();
        var snapshot = CreateToolhelp32Snapshot(AllProcesses, 0);
        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        for (var more = Process32First(snapshot, ref entry); more; more = Process32Next(snapshot, ref entry))
        {
            all.Add((entry.Id, entry.ParentId));
        }

        _ = CloseHandle(snapshot);
        return all.ToLookup(p => p.ParentId, p => p.Id);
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

    private static long MemoryOf(nint process) => CountersOf(process).PagefileUsage;

    private static long MostMemoryOf(nint process) => CountersOf(process).PeakPagefileUsage;

    private static ProcessCounters CountersOf(nint process)
    {
        var counters = new ProcessCounters { Size = (uint)Marshal.SizeOf<ProcessCounters>() };
        return GetProcessMemoryInfo(process, ref counters, counters.Size) ? counters : default;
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

    /// <summary>PROCESS_MEMORY_COUNTERS on 64-bit Windows; we only read the memory it has asked for, now and at most.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct ProcessCounters
    {
        [FieldOffset(0)]
        public uint Size;

        [FieldOffset(56)]
        public long PagefileUsage;

        [FieldOffset(64)]
        public long PeakPagefileUsage;
    }
}
