namespace GpuStick.Core.Line;

/// <summary>
/// Knows when a running job takes so much longer than expected that its session should hear about it: half as long
/// again as the estimate, and at least <see cref="Margin" /> more. If it goes on, the session hears it again each time
/// the job has run twice as long as at the last warning. Not thread safe.
/// </summary>
public sealed class LateWarnings
{
    /// <summary>How far past its estimate a job is at least. Without it, a job of 1 minute would warn after 90 seconds.</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromMinutes(10);

    private const int LongestCommand = 160;

    private readonly Dictionary<JobId, TimeSpan> next = [];

    /// <summary>Tells whether the session of a running job should be warned now.</summary>
    /// <param name="job">The job.</param>
    /// <param name="now">The time.</param>
    /// <returns>True when it is late, and later than at the last warning.</returns>
    public bool IsDue(Job job, DateTimeOffset now) => job.IsStarted && now - job.StartedAt >= next.GetValueOrDefault(job.Id, First(job.Estimate));

    /// <summary>Writes the warning about a job, and sets when the next one is due.</summary>
    /// <param name="job">The job.</param>
    /// <param name="now">The time.</param>
    /// <returns>The text.</returns>
    public string Warn(Job job, DateTimeOffset now)
    {
        var time = now - job.StartedAt;
        next[job.Id] = 2 * time;
        return $"\"{job.Why}\" should take {Words.Span(job.Estimate)}, but has run for {Time(job, now)}, since {Words.Clock(job.StartedAt)}. If it still runs at {Words.Clock(job.StartedAt + (2 * time))}, you hear this again. Its command: {Short(job.Command)}";
    }

    /// <summary>Writes how long a job has run, in whole minutes that have passed.</summary>
    /// <param name="job">The job.</param>
    /// <param name="now">The time.</param>
    /// <returns>The text.</returns>
    public static string Time(Job job, DateTimeOffset now) => Words.Span(TimeSpan.FromMinutes(Math.Floor((now - job.StartedAt).TotalMinutes)));

    /// <summary>Forgets the jobs that no longer run.</summary>
    /// <param name="running">The jobs that do.</param>
    public void Keep(IReadOnlyList<Job> running)
    {
        foreach (var gone in next.Keys.Except(running.Select(j => j.Id)).ToArray())
        {
            next.Remove(gone);
        }
    }

    private static TimeSpan First(TimeSpan estimate) => estimate + (estimate / 2 > Margin ? estimate / 2 : Margin);

    private static string Short(string command) => command.Length <= LongestCommand ? command : $"{command[..LongestCommand]}...";
}
