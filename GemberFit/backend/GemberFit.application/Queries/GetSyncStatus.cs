namespace GemberFit.application.Queries;

/// <summary>What has the backend received so far?</summary>
public sealed record GetSyncStatus : IQuery<SyncStatus>;
