namespace Zeef.application.ReadModels;

/// <summary>The numbers on the tab bar.</summary>
public sealed record DownloadCounts
{
    /// <summary>Downloads between "Downloaden" and the library (not seeding).</summary>
    public int Running { get; init; }

    /// <summary>Downloads in quarantine.</summary>
    public int Quarantined { get; init; }
}
