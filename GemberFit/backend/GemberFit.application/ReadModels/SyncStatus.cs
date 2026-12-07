namespace GemberFit.application.ReadModels;

/// <summary>What the backend has received so far: shown in Instellingen, and how milestone 1 is checked.</summary>
public sealed record SyncStatus
{
    /// <summary>One line per kind of data.</summary>
    public IReadOnlyList<RecordTypeStatus> Types { get; init; } = [];

    /// <summary>The maximum heart rate the model uses, and where it comes from (PLAN.md D30).</summary>
    public MaxHeartRate MaxHeartRate { get; init; } = new MaxHeartRate();
}
