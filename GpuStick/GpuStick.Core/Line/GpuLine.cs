namespace GpuStick.Core.Line;

/// <summary>
/// Who has the GPU, and who waits for it: first come, first served. A job has the GPU to itself, or shares it with
/// others up to <see cref="MostShared" />. Nobody overtakes, or a job that needs a lot would never start.
/// "Blocked" is when the user has the GPU: the switch is on, or a program of theirs keeps it busy. Blocking never
/// stops a job that runs. Not thread safe.
/// </summary>
public sealed class GpuLine
{
    /// <summary>The share of a job that must have the GPU to itself.</summary>
    public const int Everything = 100;

    /// <summary>What the jobs that run side by side may use together, in percent.</summary>
    public const int MostShared = 95;

    private readonly List<Job> running = [];
    private readonly List<Job> waiting = [];

    /// <summary>The jobs that have the GPU.</summary>
    public IReadOnlyList<Job> Running => running;

    /// <summary>The jobs in line, first one first.</summary>
    public IReadOnlyList<Job> Waiting => waiting;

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

    /// <summary>Removes a job that is done, or whose session is gone.</summary>
    /// <param name="id">The job.</param>
    public void Remove(JobId id)
    {
        running.RemoveAll(j => j.Id == id);
        waiting.RemoveAll(j => j.Id == id);
    }

    /// <summary>The user lets a waiting job run, whatever the switch says.</summary>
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

        foreach (var job in InTurn())
        {
            if (!Fits(job, running))
            {
                break;
            }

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

    /// <summary>Works out when each waiting job can start, if everybody keeps to their estimate.</summary>
    /// <param name="now">The time.</param>
    /// <returns>The expected start of each job in <see cref="Waiting" />.</returns>
    public IReadOnlyList<DateTimeOffset> ExpectedStarts(DateTimeOffset now)
    {
        var busy = running.ConvertAll(j => (End: j.ExpectedEnd(now), Job: j));
        var starts = new Dictionary<JobId, DateTimeOffset>();
        var at = now;
        foreach (var job in InTurn())
        {
            busy.RemoveAll(b => b.End <= at && b.End > now);
            while (!Fits(job, busy.Select(b => b.Job)))
            {
                at = busy.Min(b => b.End);
                busy.RemoveAll(b => b.End <= at);
            }

            starts[job.Id] = at;
            busy.Add((at + job.Estimate, job));
        }

        return waiting.ConvertAll(j => starts[j.Id]);
    }

    /// <summary>Works out how long jobs take together, if nobody else uses the GPU: side by side where they fit.</summary>
    /// <param name="jobs">The jobs, at least one.</param>
    /// <returns>The time from the first start to the last end.</returns>
    public static TimeSpan Together(IReadOnlyList<Job> jobs)
    {
        var line = new GpuLine();
        line.waiting.AddRange(jobs);
        var start = DateTimeOffset.UnixEpoch;
        return line.ExpectedStarts(start).Zip(jobs, (at, job) => at + job.Estimate - start).Max();
    }

    /// <summary>Tells how much of the GPU a new job can get right away.</summary>
    /// <returns>The share in percent; 0 when there is no room, or others are waiting.</returns>
    public int Room()
    {
        if (waiting.Count > 0)
        {
            return 0;
        }

        return running.Count == 0 ? Everything : Math.Max(0, MostShared - running.Sum(j => j.Share));
    }

    /// <summary>Tells whether there is room for a waiting job next to the ones that run.</summary>
    /// <param name="job">The job.</param>
    /// <returns>True when it would start now, if the user agreed.</returns>
    public bool HasRoomFor(Job job) => Fits(job, running);

    private static bool Fits(Job job, IEnumerable<Job> others)
    {
        var used = others.Sum(j => j.Share);
        return used == 0 || (!job.IsExclusive && used + job.Share <= MostShared);
    }

    /// <summary>The waiting jobs in the order they start: the ones the user agreed to go first.</summary>
    private Job[] InTurn() => [.. waiting.OrderByDescending(j => j.HasUserOk)];

    private bool IsReplaced(Job job) => job.Mode != RunMode.UserOk && waiting.Exists(j => j.Mode == RunMode.UserOk && j.IsSameWork(job));

    private List<Decision> Take(Predicate<Job> which, Verdict verdict)
    {
        var taken = waiting.FindAll(which);
        waiting.RemoveAll(taken.Contains);
        return taken.ConvertAll(j => new Decision(j, verdict));
    }
}
