namespace GpuStick.Core.Line;

/// <summary>
/// Keeps count of how much time short jobs got by going ahead of the jobs in line. A short job counts for its estimate, for
/// longer when it runs over, and for what it really took once it is done. Not thread safe.
/// </summary>
internal sealed class Passes
{
    private readonly List<Pass> passes;

    /// <summary>Initializes a new instance of the <see cref="Passes" /> class, with nothing counted yet.</summary>
    public Passes()
        : this([])
    {
    }

    private Passes(List<Pass> passes) => this.passes = passes;

    /// <summary>Takes note of a job that starts before others that asked earlier.</summary>
    /// <param name="started">The job that starts.</param>
    /// <param name="passed">The jobs it goes ahead of.</param>
    public void Add(Job started, IEnumerable<Job> passed) => passes.AddRange(passed.Select(j => new Pass(j.Id, started, started.Estimate, IsOver: false)));

    /// <summary>Tells how much time others got by going ahead of a job.</summary>
    /// <param name="waiting">The job.</param>
    /// <returns>The time in total.</returns>
    public TimeSpan For(JobId waiting) => passes.Where(p => p.Waiting == waiting).Aggregate(TimeSpan.Zero, (sum, p) => sum + p.Time);

    /// <summary>Counts again with what the jobs really take, and forgets the jobs that no longer wait.</summary>
    /// <param name="waiting">The jobs in line.</param>
    /// <param name="running">The jobs that run.</param>
    /// <param name="now">The time.</param>
    public void Count(IReadOnlyList<Job> waiting, IReadOnlyList<Job> running, DateTimeOffset now)
    {
        passes.RemoveAll(p => waiting.All(j => j.Id != p.Waiting));
        for (var i = 0; i < passes.Count; i++)
        {
            var pass = passes[i];
            if (!pass.IsOver)
            {
                var took = now > pass.By.StartedAt ? now - pass.By.StartedAt : TimeSpan.Zero;
                var runs = running.Any(j => j.Id == pass.By.Id);
                passes[i] = pass with { Time = runs && took < pass.By.Estimate ? pass.By.Estimate : took, IsOver = !runs };
            }
        }
    }

    /// <summary>Copies the count, to try out what will happen.</summary>
    /// <returns>A copy.</returns>
    public Passes Copy() => new([.. passes]);

    /// <summary>One job that went ahead of another.</summary>
    /// <param name="Waiting">The job that still waits.</param>
    /// <param name="By">The job that went ahead.</param>
    /// <param name="Time">The time it got that way.</param>
    /// <param name="IsOver">Whether it is done, so the time won't change any more.</param>
    private readonly record struct Pass(JobId Waiting, Job By, TimeSpan Time, bool IsOver);
}
