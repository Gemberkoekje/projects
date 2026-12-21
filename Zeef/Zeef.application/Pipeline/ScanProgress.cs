using System.Collections.Concurrent;

namespace Zeef.application.Pipeline;

/// <summary>
/// How far the scan of each download is, for the Bezig page. Only in memory: a scan happens within one
/// worker tick, so after a restart there is nothing to remember.
/// </summary>
/// <remarks>Thread-safe: the worker writes while pages read.</remarks>
public sealed class ScanProgress
{
    private readonly ConcurrentDictionary<SoftwareDownloadId, (int Done, int Total)> scans = new();

    /// <summary>How many files of a download are scanned, if a scan is running.</summary>
    /// <param name="id">The download.</param>
    /// <returns>Done and total, or 0 of 0 when no scan is running.</returns>
    public (int Done, int Total) Of(SoftwareDownloadId id) => scans.TryGetValue(id, out var progress) ? progress : (0, 0);

    /// <summary>Records progress.</summary>
    /// <param name="id">The download.</param>
    /// <param name="done">Files scanned so far.</param>
    /// <param name="total">Files to scan.</param>
    public void Report(SoftwareDownloadId id, int done, int total) => scans[id] = (done, total);

    /// <summary>Forgets a download's scan, finished or failed.</summary>
    /// <param name="id">The download.</param>
    public void Clear(SoftwareDownloadId id) => scans.TryRemove(id, out _);
}
