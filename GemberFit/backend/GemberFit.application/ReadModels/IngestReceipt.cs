namespace GemberFit.application.ReadModels;

/// <summary>The confirmation of a stored batch; only after it may the phone keep its new change token.</summary>
public sealed record IngestReceipt
{
    /// <summary>The number of records stored (after removing repeats within the batch).</summary>
    public int Records { get; init; }

    /// <summary>The number of hours of steps stored.</summary>
    public int StepHours { get; init; }

    /// <summary>The number of deleted ids handled, whether or not the backend had them.</summary>
    public int Deleted { get; init; }
}
