namespace GpuStick.Core.Line;

/// <summary>
/// Who has the GPU or a lot of the PC's memory, and who waits for it. A job has the GPU to itself, or shares it with
/// others up to <see cref="MostShared" />. It gets memory when that is really free, to itself if it asks for that.
/// First come, first served, except that a short job may go ahead of longer ones that wait for the same thing. Each job
/// lets others ahead for <see cref="MostPassed" /> in total and no longer, or a job that needs a lot would never start.
/// "Blocked" is when the user has the GPU: the switch is on, or a program of theirs keeps it busy. Blocking never
/// stops a job that runs. Not thread safe.
/// </summary>
public sealed class GpuLine
{
    /// <summary>The share of a job that must have the GPU to itself.</summary>
    public const int Everything = 100;

    /// <summary>What the jobs that run side by side may use together, in percent.</summary>
    public const int MostShared = 95;

    /// <summary>
    /// How long a job waits for memory that the user's own programs use, before its session asks the user. A build or a
    /// page with a lot of pictures is over by then.
    /// </summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How long a job lets shorter ones go ahead, all of them together. It starts that much later at most, if the shorter ones
    /// keep to their estimate.
    /// </summary>
    public static readonly TimeSpan MostPassed = TimeSpan.FromMinutes(5);

    /// <summary>How many times as long a job must take for a shorter one to go ahead of it.</summary>
    private const int MuchLonger = 2;

    private readonly List<Job> running = [];
    private readonly List<Job> waiting = [];
    private readonly Dictionary<JobId, DateTimeOffset> shortSince = [];
    private readonly Passes passes = new();
    private PcMemory memory = PcMemory.Unknown;

    /// <summary>The jobs that run.</summary>
    public IReadOnlyList<Job> Running => running;

    /// <summary>The jobs in line, first one first.</summary>
    public IReadOnlyList<Job> Waiting => waiting;

    /// <summary>The memory of the PC, as it was last measured.</summary>
    public PcMemory Memory => memory;

    /// <summary>Adds a job: in line by the time it asked, or as running when it already started.</summary>
    /// <param name="job">The job.</param>
    /// <param name="blocked">Whether the user has the GPU.</param>
    /// <returns><see cref="Verdict.Ask" /> when it may not even wait; otherwise <see cref="Verdict.Wait" />.</returns>
    public Verdict Add(Job job, bool blocked)
    {
        if (job.IsStarted)
        {
            running.Add(job);
            return Verdict.Wait;
        }

        if (blocked && job.Mode == RunMode.Ask)
        {
            return Verdict.Ask;
        }

        var place = waiting.FindIndex(w => w.AskedAt > job.AskedAt);
        waiting.Insert(place < 0 ? waiting.Count : place, job);
        return Verdict.Wait;
    }

    /// <summary>Takes over a new measurement of the memory. Call it before anything that depends on it.</summary>
    /// <param name="now">The memory now.</param>
    public void Measured(PcMemory now) => memory = now;

    /// <summary>Removes a job that is done, or whose session is gone.</summary>
    /// <param name="id">The job.</param>
    public void Remove(JobId id)
    {
        running.RemoveAll(j => j.Id == id);
        waiting.RemoveAll(j => j.Id == id);
    }

    /// <summary>The user lets a waiting job run, whatever the switch says and however little memory is free.</summary>
    /// <param name="id">The job.</param>
    public void Let(JobId id)
    {
        var place = waiting.FindIndex(j => j.Id == id);
        if (place >= 0)
        {
            waiting[place] = waiting[place] with { IsLet = true };
        }
    }

    /// <summary>Takes back every <see cref="Let" /> of a job that hasn't started: the user wants the GPU after all.</summary>
    public void AskAgain()
    {
        for (var place = 0; place < waiting.Count; place++)
        {
            waiting[place] = waiting[place] with { IsLet = false };
        }
    }

    /// <summary>Moves the line. Call it after every change.</summary>
    /// <param name="blocked">Whether the user has the GPU.</param>
    /// <param name="now">The time.</param>
    /// <returns>The jobs that leave the line, and what they hear.</returns>
    public IReadOnlyList<Decision> Decide(bool blocked, DateTimeOffset now)
    {
        var decisions = Take(IsReplaced, Verdict.Replaced);
        KeepShortSince(now);
        decisions.AddRange(Take(j => j.Mode == RunMode.Ask && shortSince.TryGetValue(j.Id, out var since) && (blocked || now - since >= Patience), Verdict.Ask));

        passes.Count(waiting, running, now);
        foreach (var (job, passed) in Turns(InTurn(), running, passes))
        {
            if (!blocked || job.HasUserOk)
            {
                var started = job with { StartedAt = now };
                waiting.Remove(job);
                running.Add(started);
                passes.Add(started, passed);
                decisions.Add(new Decision(started, Verdict.Go));
            }
            else if (job.Mode == RunMode.Ask)
            {
                // Its turn has come, but the user has the GPU.
                waiting.Remove(job);
                decisions.Add(new Decision(job, Verdict.Ask));
            }
        }

        return decisions;
    }

    /// <summary>Works out when each waiting job can start, if everybody keeps to their estimate and the user agrees.</summary>
    /// <param name="now">The time.</param>
    /// <returns>
    /// The expected start of each job in <see cref="Waiting" />. It means nothing for one that <see cref="IsShort" />.
    /// </returns>
    public IReadOnlyList<DateTimeOffset> ExpectedStarts(DateTimeOffset now)
    {
        var busy = running.ConvertAll(j => (End: j.ExpectedEnd(now), Job: j));
        var starts = new Dictionary<JobId, DateTimeOffset>();
        var left = InTurn();
        var expected = passes.Copy();
        var at = now;
        while (true)
        {
            var others = busy.ConvertAll(b => b.Job);
            foreach (var (job, passed) in Turns(left, others, expected))
            {
                others.Add(job);
                expected.Add(job, passed);
                busy.Add((at + job.Estimate, job));
                starts[job.Id] = at;
            }

            left = Array.FindAll(left, j => !starts.ContainsKey(j.Id));
            if (left.Length == 0 || busy.Count == 0)
            {
                return waiting.ConvertAll(j => starts.GetValueOrDefault(j.Id, at));
            }

            at = busy.Min(b => b.End);
            busy.RemoveAll(b => b.End <= at);
        }
    }

    /// <summary>Gives the jobs in line in the order they will start, as far as that can be told now.</summary>
    /// <param name="now">The time.</param>
    /// <returns>
    /// Each job in <see cref="Waiting" /> with its expected start. Those that wait for the user's own memory come first: they
    /// need the user, and their start means nothing.
    /// </returns>
    public IReadOnlyList<(Job Job, DateTimeOffset Start)> InOrder(DateTimeOffset now)
        => [.. waiting.Zip(ExpectedStarts(now)).OrderBy(w => WaitsForUsersMemory(w.First) ? DateTimeOffset.MinValue : w.Second)];

    /// <summary>Works out how long jobs take together, if no other jobs run: side by side where they fit.</summary>
    /// <param name="jobs">The jobs, at least one.</param>
    /// <returns>The time from the first start to the last end.</returns>
    public TimeSpan Together(IReadOnlyList<Job> jobs)
    {
        var line = new GpuLine();
        line.Measured(memory with { Free = memory.ForJobs + PcMemory.KeptFree, Taken = new Dictionary<JobId, double>() });
        line.waiting.AddRange(jobs.Select(j => j with { IsLet = true }));
        var start = DateTimeOffset.UnixEpoch;
        return line.ExpectedStarts(start).Zip(jobs, (at, job) => at + job.Estimate - start).Max();
    }

    /// <summary>Tells how much of the GPU a new job can get right away.</summary>
    /// <returns>The share in percent; 0 when there is no room, or others are waiting for it.</returns>
    public int Room()
    {
        if (waiting.Exists(j => j.UsesGpu && !WaitsForUsersMemory(j)))
        {
            return 0;
        }

        var used = running.Sum(j => j.Share);
        return used == 0 ? Everything : Math.Max(0, MostShared - used);
    }

    /// <summary>Tells how much memory a new job can get right away.</summary>
    /// <returns>The memory in GB; 0 when there is no room, or others are waiting for it.</returns>
    public double MemoryRoom() => running.Exists(j => j.IsMemoryExclusive) || waiting.Exists(j => j.NeedsMemory && !WaitsForUsersMemory(j) && FitsOnGpu(j, running))
        ? 0
        : Math.Max(0, memory.ForJobs - running.Sum(memory.Claim));

    /// <summary>Tells whether there is room for a waiting job next to the ones that run.</summary>
    /// <param name="job">The job.</param>
    /// <returns>True when it would start now, if the user agreed.</returns>
    public bool HasRoomFor(Job job) => FitsOnGpu(job, running) && FitsInMemory(job with { IsLet = true }, running);

    /// <summary>
    /// Tells whether a job needs more memory than there would be if no other job ran. The user's own programs have it, so
    /// waiting for other sessions doesn't help.
    /// </summary>
    /// <param name="job">The job.</param>
    /// <returns>True when only the user can make room, or let it run anyway.</returns>
    public bool IsShort(Job job) => job.Memory > 0 && job.Memory > memory.ForJobs;

    /// <summary>Gives the jobs whose turn it is, one by one, with the jobs that each of them goes ahead of.</summary>
    /// <param name="jobs">The jobs in line, first one first.</param>
    /// <param name="others">The jobs next to it. Add each job that starts before asking for the next one.</param>
    /// <param name="counted">How much time others got so far. Add each job that starts here too.</param>
    private IEnumerable<(Job Job, IReadOnlyList<Job> Passed)> Turns(Job[] jobs, List<Job> others, Passes counted)
    {
        var left = jobs.ToList();
        while (Next(left, others, counted) is [var next, .. var passed])
        {
            left.Remove(next);
            yield return (next, passed);
        }
    }

    /// <summary>
    /// Finds the shortest job that can start now and may go ahead of everyone before it who wants the same thing. A job that
    /// waits for the GPU keeps it for itself, and one that has its turn on the GPU but waits for memory keeps both.
    /// </summary>
    /// <returns>The job, followed by the ones it goes ahead of; or nothing.</returns>
    private Job[] Next(List<Job> jobs, List<Job> others, Passes counted)
    {
        Job[] next = [];
        var before = new List<(Job Job, bool KeepsMemory)>();

        // One that waits for the user's own memory can wait for hours, so it holds nobody up.
        foreach (var job in jobs.Where(j => !WaitsForUsersMemory(j)))
        {
            var forGpu = job.UsesGpu ? before.FindAll(b => b.Job.UsesGpu) : [];
            var forMemory = job.NeedsMemory ? before.FindAll(b => b.KeepsMemory) : [];
            var hasGpu = FitsOnGpu(job, others) && forGpu.TrueForAll(b => MayPass(job, b.Job, counted));
            var hasMemory = FitsInMemory(job, others) && forMemory.TrueForAll(b => MayPass(job, b.Job, counted));
            if (hasGpu && hasMemory && (next.Length == 0 || job.Estimate < next[0].Estimate))
            {
                next = [job, .. forGpu.Union(forMemory).Select(b => b.Job)];
            }

            before.Add((job, job.NeedsMemory && hasGpu));
        }

        return next;
    }

    /// <summary>Whether a job may go ahead of one that asked earlier. Nobody goes ahead of a job that the user agreed to.</summary>
    private static bool MayPass(Job job, Job earlier, Passes counted)
        => !earlier.HasUserOk && job.Estimate * MuchLonger <= earlier.Estimate && counted.For(earlier.Id) + job.Estimate <= MostPassed;

    private static bool FitsOnGpu(Job job, List<Job> others)
    {
        var used = others.Sum(j => j.Share);
        return !job.UsesGpu || used == 0 || (!job.IsGpuExclusive && used + job.Share <= MostShared);
    }

    private bool FitsInMemory(Job job, List<Job> others)
    {
        var rivals = others.FindAll(j => j.NeedsMemory);
        if (!job.NeedsMemory || rivals.Count == 0)
        {
            // Nobody is in the way. If the user's own programs have the memory, it is up to the user.
            return job.Memory == 0 || (IsShort(job) && job.HasUserOk) || job.Memory + others.Sum(memory.Claim) <= memory.ForJobs;
        }

        return !job.IsMemoryExclusive
            && !rivals.Exists(j => j.IsMemoryExclusive)
            && job.Memory + others.Sum(memory.Claim) <= memory.ForJobs;
    }

    private bool WaitsForUsersMemory(Job job) => IsShort(job) && !job.HasUserOk;

    /// <summary>The waiting jobs in the order they start: the ones the user agreed to go first.</summary>
    private Job[] InTurn() => [.. waiting.OrderByDescending(j => j.HasUserOk)];

    private void KeepShortSince(DateTimeOffset now)
    {
        var missing = waiting.FindAll(WaitsForUsersMemory).ConvertAll(j => j.Id);
        foreach (var gone in shortSince.Keys.Except(missing).ToArray())
        {
            shortSince.Remove(gone);
        }

        missing.ForEach(id => shortSince.TryAdd(id, now));
    }

    private bool IsReplaced(Job job) => job.Mode != RunMode.UserOk && waiting.Exists(j => j.Mode == RunMode.UserOk && j.IsSameWork(job));

    private List<Decision> Take(Predicate<Job> which, Verdict verdict)
    {
        var taken = waiting.FindAll(which);
        waiting.RemoveAll(taken.Contains);
        return taken.ConvertAll(j => new Decision(j, verdict));
    }
}
