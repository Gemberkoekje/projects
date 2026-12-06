namespace GemberFit.Api.Contracts;

/// <summary>
/// The body of <c>POST /api/ingest</c>: one upload from the phone. See NOTES.md for an example.
/// </summary>
public sealed record IngestRequest
{
    /// <summary>New and changed Health Connect records, each with a <c>type</c>.</summary>
    public IReadOnlyList<RecordDto> Records { get; init; } = [];

    /// <summary>Hours of steps, re-summed by the phone.</summary>
    public IReadOnlyList<StepsHourDto> StepHours { get; init; } = [];

    /// <summary>Ids of records deleted in Health Connect.</summary>
    public IReadOnlyList<string> Deleted { get; init; } = [];

    /// <summary>The command this request asks for.</summary>
    /// <returns>The command.</returns>
    public IngestBatch ToCommand() => new IngestBatch
    {
        Records = (Records ?? []).Select(record => record.ToRecord()).ToArray(),
        StepHours = (StepHours ?? []).Select(hour => new StepsHourUpload { Start = hour.Start, Minutes = hour.Minutes ?? [] }).ToArray(),
        Deleted = Deleted ?? [],
    };
}
