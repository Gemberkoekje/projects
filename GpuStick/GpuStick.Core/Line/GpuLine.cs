namespace GpuStick.Core.Line;

/// <summary>
/// Who has the GPU or a lot of the PC's memory, and who waits for it: first come, first served. A job has the GPU to
/// itself, or shares it with others up to <see cref="MostShared" />. It gets memory when that is really free, to itself
/// if it asks for that. Nobody overtakes a job that waits for the same thing, or a job that needs a lot would never start.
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

    private readonly List<Job> running = [];
    private readonly List<Job> waiting = [];
    private readonly Dictionary<JobId, DateTimeOffset> shortSince = [];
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

        foreach (var job in Turns(InTurn(), running))
        {
            if (!blocked || job.HasUserOk)
            {
                var started = job with { StartedAt = now };
                waiting.Remove(job);
                running.Add(started);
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
        var at = now;
        while (true)
        {
            var others = busy.ConvertAll(b => b.Job);
            foreach (var job in Turns(left, others))
            {
                others.Add(job);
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

    /// <summary>
    /// Gives the jobs that fit, one by one. Nobody overtakes: a job that waits for the GPU keeps it for itself, and one
    /// that has its turn on the GPU but waits for memory keeps both.
    /// </summary>
    /// <param name="jobs">The jobs, in the order they start.</param>
    /// <param name="others">The jobs next to it. Add each job that starts before asking for the next one.</param>
    private IEnumerable<Job> Turns(Job[] jobs, List<Job> others)
    {
        var (gpuIsOpen, memoryIsOpen) = (true, true);
        foreach (var job in jobs)
        {
            if (WaitsForUsersMemory(job))
            {
                // That can take hours, so it holds nobody up.
                continue;
            }

            if (job.UsesGpu && !(gpuIsOpen && FitsOnGpu(job, others)))
            {
                gpuIsOpen = false;
            }
            else if (job.NeedsMemory && !(memoryIsOpen && FitsInMemory(job, others)))
            {
                memoryIsOpen = false;
                gpuIsOpen &= !job.UsesGpu;
            }
            else
            {
                yield return job;
            }
        }
    }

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
