namespace GpuStick.App;

/// <summary>Who has the GPU.</summary>
internal enum Holder
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Nobody.</summary>
    Free = 1,

    /// <summary>A session.</summary>
    Session = 2,

    /// <summary>The user.</summary>
    You = 3,
}

/// <summary>A row of "Who has the GPU" or "PC memory", ready to display.</summary>
internal sealed record HolderRow
{
    /// <summary>The kind, for the icon.</summary>
    public required Holder Kind { get; init; }

    /// <summary>The session, "You" or "Free".</summary>
    public required string Title { get; init; }

    /// <summary>How much it takes, or an empty string.</summary>
    public string Share { get; init; } = string.Empty;

    /// <summary>The line below it.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>When it is done, such as "done ~14:45".</summary>
    public string When { get; init; } = string.Empty;

    /// <summary>How long that is from now, such as "25 min left".</summary>
    public string WhenNote { get; init; } = string.Empty;

    /// <summary>Makes the row of a job that runs.</summary>
    /// <param name="job">The job.</param>
    /// <param name="share">How much it takes.</param>
    /// <param name="mine">The switch of the PC that it runs on.</param>
    /// <param name="now">The time.</param>
    /// <returns>The row.</returns>
    public static HolderRow Session(Job job, string share, GpuSwitch mine, DateTimeOffset now) => new()
    {
        Kind = Holder.Session,
        Title = job.Who,
        Share = share,
        Note = job switch
        {
            _ when mine.IsOn && job.StartedAt < mine.Since => $"Finishing: {job.Why}",
            { UsesGpu: false, IsMemoryExclusive: true } => $"Exclusive: {job.Why}",
            _ => job.Why,
        },
        When = $"done ~{Words.Clock(job.StartedAt + job.Estimate)}",
        WhenNote = Words.Left(job, now),
    };
}

/// <summary>A session in line, with all its jobs, ready to display.</summary>
internal sealed record WaitingRow
{
    /// <summary>The session.</summary>
    public required string Title { get; init; }

    /// <summary>How much it needs, or an empty string when that differs per job.</summary>
    public required string Share { get; init; }

    /// <summary>What its job is for, or how many jobs it has.</summary>
    public required string Note { get; init; }

    /// <summary>Why it can't start without the user, or an empty string.</summary>
    public required string Problem { get; init; }

    /// <summary>When it starts, or how long it needs.</summary>
    public required string When { get; init; }

    /// <summary>The line below that.</summary>
    public required string WhenNote { get; init; }

    /// <summary>The button that lets it run, or an empty string for no button.</summary>
    public required string LetText { get; init; }

    /// <summary>The jobs that button lets run.</summary>
    public required IReadOnlyList<JobId> ToLet { get; init; }

    /// <summary>The button that shows or hides its jobs, or an empty string when it has only one.</summary>
    public required string FoldText { get; init; }

    /// <summary>Its jobs, or nothing while they are hidden.</summary>
    public required IReadOnlyList<WaitingJob> Jobs { get; init; }

    /// <summary>Compares the lists by what is in them, so rows are only replaced when they look different.</summary>
    /// <param name="other">The other row.</param>
    /// <returns>True when they are the same.</returns>
    public bool Equals(WaitingRow other) => other is not null
        && (Title, Share, Note, Problem, When, WhenNote, LetText, FoldText) == (other.Title, other.Share, other.Note, other.Problem, other.When, other.WhenNote, other.LetText, other.FoldText)
        && ToLet.SequenceEqual(other.ToLet)
        && Jobs.SequenceEqual(other.Jobs);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Title, Note, When);
}

/// <summary>One job of a session that has more of them in line, ready to display.</summary>
internal sealed record WaitingJob
{
    /// <summary>The job.</summary>
    public required JobId Id { get; init; }

    /// <summary>What it is for.</summary>
    public required string Name { get; init; }

    /// <summary>How much it needs, or an empty string when the row of the session says it.</summary>
    public required string Share { get; init; }

    /// <summary>When it starts, or an empty string when it waits for the user.</summary>
    public required string Start { get; init; }

    /// <summary>How long it needs.</summary>
    public required string Needs { get; init; }

    /// <summary>Whether the user can let it run.</summary>
    public required bool CanLet { get; init; }
}
