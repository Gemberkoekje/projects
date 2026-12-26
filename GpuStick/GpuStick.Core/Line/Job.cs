namespace GpuStick.Core.Line;

/// <summary>GPU work of a session: waiting in line, or running.</summary>
public sealed record Job
{
    /// <summary>Identifies the job.</summary>
    public required JobId Id { get; init; }

    /// <summary>The session or project, such as "Vista".</summary>
    public required string Who { get; init; }

    /// <summary>What it is for, such as "Reference render".</summary>
    public required string Why { get; init; }

    /// <summary>How long the session thinks it takes.</summary>
    public required TimeSpan Estimate { get; init; }

    /// <summary>
    /// How much of the GPU it needs, in percent: the larger of its usage and its memory. The session estimates it;
    /// Windows can't hold a program to it. <see cref="GpuLine.Everything" /> means that nobody else may run.
    /// </summary>
    public required int Share { get; init; }

    /// <summary>What to do when the user has the GPU.</summary>
    public required RunMode Mode { get; init; }

    /// <summary>The command it runs, to recognise the same work.</summary>
    public required string Command { get; init; }

    /// <summary>The folder it runs in.</summary>
    public required string Folder { get; init; }

    /// <summary>When it joined the line.</summary>
    public required DateTimeOffset AskedAt { get; init; }

    /// <summary>When it started, or <see cref="DateTimeOffset.MinValue" /> while it waits.</summary>
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.MinValue;

    /// <summary>Whether the user clicked "Let it run now".</summary>
    public bool IsLet { get; init; }

    /// <summary>Whether it must have the GPU to itself, such as for a performance test.</summary>
    public bool IsExclusive => Share == GpuLine.Everything;

    /// <summary>Whether it has started.</summary>
    public bool IsStarted => StartedAt > DateTimeOffset.MinValue;

    /// <summary>Whether the user agreed to this job, whatever the switch says.</summary>
    public bool HasUserOk => IsLet || Mode == RunMode.UserOk;

    /// <summary>When it should be done; now, for a job past its estimate.</summary>
    /// <param name="now">The time.</param>
    /// <returns>The expected end.</returns>
    public DateTimeOffset ExpectedEnd(DateTimeOffset now) => StartedAt + Estimate > now ? StartedAt + Estimate : now;

    /// <summary>Whether another job is the same work, asked for again.</summary>
    /// <param name="other">The other job.</param>
    /// <returns>True for the same session, command and folder.</returns>
    public bool IsSameWork(Job other) => Who == other.Who && Command == other.Command && Folder == other.Folder;
}
