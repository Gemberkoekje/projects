namespace GemberFit.application.ReadModels;

/// <summary>How much of one kind of data the backend has, and up to when.</summary>
public sealed record RecordTypeStatus
{
    /// <summary>The kind of data.</summary>
    public RecordType Type { get; init; }

    /// <summary>The number of records (for steps: of hours).</summary>
    public int Count { get; init; }

    /// <summary>
    /// The end of the latest record (for steps: of the last minute with steps). Meaningless when
    /// <see cref="Count"/> is zero.
    /// </summary>
    public DateTimeOffset Latest { get; init; }
}
