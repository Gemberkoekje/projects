namespace GpuStick.Core.Line;

/// <summary>The memory of the PC at one moment, in GB.</summary>
public sealed record PcMemory
{
    /// <summary>What stays free for the user when a job starts.</summary>
    public const double KeptFree = 2;

    /// <summary>Nothing measured yet: no job waits for memory.</summary>
    public static readonly PcMemory Unknown = new() { Total = 0, Free = double.PositiveInfinity };

    /// <summary>All of it.</summary>
    public required double Total { get; init; }

    /// <summary>What programs can get right away.</summary>
    public required double Free { get; init; }

    /// <summary>What the programs of each running job use.</summary>
    public IReadOnlyDictionary<JobId, double> Taken { get; init; } = new Dictionary<JobId, double>();

    /// <summary>What is in use.</summary>
    public double Used => Total - Free;

    /// <summary>What all jobs can have together: the user's own programs keep what they use, and get <see cref="KeptFree" />.</summary>
    public double ForJobs => Free + Taken.Values.Sum() - KeptFree;

    /// <summary>What a running job uses.</summary>
    /// <param name="job">The job.</param>
    /// <returns>The memory; 0 when it hasn't been measured yet.</returns>
    public double TakenBy(Job job) => Taken.GetValueOrDefault(job.Id);

    /// <summary>What to count for a job: what it asked for, also while it hasn't taken that yet, or more when it uses more.</summary>
    /// <param name="job">The job.</param>
    /// <returns>The memory.</returns>
    public double Claim(Job job) => Math.Max(job.Memory, TakenBy(job));
}
