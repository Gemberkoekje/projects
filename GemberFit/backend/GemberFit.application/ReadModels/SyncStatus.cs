namespace GemberFit.application.ReadModels;

/// <summary>What the backend has received so far: shown in Instellingen, and how milestone 1 is checked.</summary>
public sealed record SyncStatus
{
    /// <summary>One line per kind of data.</summary>
    public IReadOnlyList<RecordTypeStatus> Types { get; init; } = [];
}
