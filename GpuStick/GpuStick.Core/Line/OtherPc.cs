namespace GpuStick.Core.Line;

/// <summary>The second PC as the line sees it. It takes tests that only need memory, when their session says that they may run there.</summary>
public sealed record OtherPc
{
    /// <summary>No tests can go there: there is none, it is off, or the user is using it.</summary>
    public static readonly OtherPc Closed = new() { IsOpen = false, Memory = PcMemory.Unknown, TimesAsLong = 1 };

    /// <summary>What a test there needs extra: copying the project, and starting.</summary>
    public static readonly TimeSpan Extra = TimeSpan.FromSeconds(30);

    /// <summary>Whether new tests may go there.</summary>
    public required bool IsOpen { get; init; }

    /// <summary>
    /// Whether it answers now. If not, nothing starts there, but tests that count on it wait for that and don't bother the user
    /// yet.
    /// </summary>
    public bool IsAnswering { get; init; } = true;

    /// <summary>Its memory, with what the tests there use of it.</summary>
    public required PcMemory Memory { get; init; }

    /// <summary>How many times as long a test takes there.</summary>
    public required double TimesAsLong { get; init; }

    /// <summary>How long a job takes there.</summary>
    /// <param name="job">The job, with the time it takes here.</param>
    /// <returns>The time.</returns>
    public TimeSpan Estimate(Job job) => (job.Estimate * TimesAsLong) + Extra;

    /// <summary>Tells whether a job can run there, now or when other tests there are done.</summary>
    /// <param name="job">The job.</param>
    /// <returns>True when it may go there, and would fit if no other test ran there.</returns>
    public bool Takes(Job job) => IsOpen && job.MayGoThere && !job.UsesGpu && !job.IsMemoryExclusive && job.Memory <= Memory.ForJobs;

    /// <summary>Tells whether there is room for a job while other tests run there.</summary>
    /// <param name="job">The job.</param>
    /// <param name="others">The tests there.</param>
    /// <returns>True when it fits next to all of them.</returns>
    internal bool HasRoom(Job job, IEnumerable<Job> others) => job.Memory + others.Sum(Memory.Claim) <= Memory.ForJobs;

    /// <summary>
    /// Works out when there should be room for a job. One that takes longer than expected counts as done any moment now, so this
    /// doesn't tell whether the job can start: use <see cref="HasRoom" /> for that.
    /// </summary>
    /// <param name="job">The job.</param>
    /// <param name="others">The tests there, with when they end.</param>
    /// <param name="now">The time.</param>
    /// <returns>Now, or when enough of the others are done.</returns>
    internal DateTimeOffset RoomAt(Job job, IEnumerable<(DateTimeOffset End, Job Job)> others, DateTimeOffset now)
    {
        var left = new Queue<(DateTimeOffset End, Job Job)>(others.OrderBy(o => o.End));
        var at = now;
        while (left.Count > 0 && !HasRoom(job, left.Select(o => o.Job)))
        {
            var end = left.Dequeue().End;
            at = end > at ? end : at;
        }

        return at;
    }
}
