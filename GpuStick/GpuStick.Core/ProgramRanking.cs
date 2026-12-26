namespace GpuStick.Core;

/// <summary>Turns the per-process GPU counters of Windows into a list of programs, busiest first.</summary>
public static class ProgramRanking
{
    /// <summary>
    /// Adds up the processes of each program. The usage of a program is that of its busiest engine (3D, copy,
    /// video and so on), as in Task Manager: the engines run side by side, so adding them would count double.
    /// </summary>
    /// <param name="engines">Usage per process and engine, in percent.</param>
    /// <param name="memory">Memory per process, in bytes.</param>
    /// <param name="names">Gives the program name of a process, or an empty string when it is gone.</param>
    /// <returns>The programs, busiest first; at equal usage, the one with the most memory first.</returns>
    public static IReadOnlyList<ProgramUsage> Rank(IReadOnlyCollection<CounterSample> engines, IReadOnlyCollection<CounterSample> memory, Func<int, string> names)
    {
        var usage = engines
            .Select(s => (Name: names(s.ProcessId), s.Part, s.Value))
            .GroupBy(s => (s.Name, s.Part))
            .GroupBy(engine => engine.Key.Name, engine => engine.Sum(s => s.Value))
            .ToDictionary(program => program.Key, program => Math.Clamp(program.Max(), 0, 100));

        var bytes = memory
            .GroupBy(s => names(s.ProcessId))
            .ToDictionary(program => program.Key, program => program.Sum(s => s.Value));

        return
        [
            .. usage.Keys.Union(bytes.Keys)
                .Where(name => name.Length > 0)
                .Select(name => new ProgramUsage { Name = name, UsagePercent = usage.GetValueOrDefault(name), Memory = bytes.GetValueOrDefault(name) })
                .OrderByDescending(p => Math.Round(p.UsagePercent))
                .ThenByDescending(p => p.Memory),
        ];
    }
}
