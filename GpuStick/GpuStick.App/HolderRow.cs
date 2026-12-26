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

/// <summary>A row of "Who has it", ready to display.</summary>
internal sealed record HolderRow
{
    /// <summary>The kind, for the icon.</summary>
    public required Holder Kind { get; init; }

    /// <summary>The session, "You" or "Free".</summary>
    public required string Title { get; init; }

    /// <summary>How much of the GPU it takes, or an empty string.</summary>
    public string Share { get; init; } = string.Empty;

    /// <summary>The line below it.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>When it is done, such as "done ~14:45".</summary>
    public string When { get; init; } = string.Empty;

    /// <summary>How long that is from now, such as "25 min left".</summary>
    public string WhenNote { get; init; } = string.Empty;
}

/// <summary>A row of the line, ready to display.</summary>
internal sealed record WaitingRow
{
    /// <summary>The job.</summary>
    public required JobId Id { get; init; }

    /// <summary>The session.</summary>
    public required string Title { get; init; }

    /// <summary>How much of the GPU it needs.</summary>
    public required string Share { get; init; }

    /// <summary>What it is for.</summary>
    public required string Note { get; init; }

    /// <summary>When it starts, or how long it needs.</summary>
    public required string When { get; init; }

    /// <summary>The line below that.</summary>
    public required string WhenNote { get; init; }

    /// <summary>Whether the user can let it run.</summary>
    public required bool CanLet { get; init; }
}
