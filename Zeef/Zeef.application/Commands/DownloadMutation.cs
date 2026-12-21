namespace Zeef.application.Commands;

/// <summary>The load → mutate → save round of every single-download command.</summary>
internal static class DownloadMutation
{
    /// <summary>Loads a download, applies a mutation and saves it.</summary>
    /// <param name="repository">Where downloads live.</param>
    /// <param name="id">The download.</param>
    /// <param name="mutation">What to do to it (may do I/O first).</param>
    /// <param name="cancellationToken">Cancels the round.</param>
    /// <returns>The saved download, or the first messages that stopped it.</returns>
    internal static async Task<Result<SoftwareDownload>> RunAsync(
        ISoftwareDownloadRepository repository,
        SoftwareDownloadId id,
        Func<SoftwareDownload, Task<Result<SoftwareDownload>>> mutation,
        CancellationToken cancellationToken)
    {
        var loaded = await repository.LoadAsync(id, cancellationToken);
        if (!loaded.IsValid)
        {
            return loaded;
        }

        var mutated = await mutation(loaded.Value);
        if (!mutated.IsValid)
        {
            return mutated;
        }

        var saved = await repository.SaveAsync(mutated.Value, cancellationToken);
        return saved.IsValid ? mutated : Result.WithMessages<SoftwareDownload>(saved.Messages);
    }

    /// <summary>The messages of a failed result on one line, for a log entry.</summary>
    /// <param name="result">The failed result.</param>
    /// <returns>The messages, separated by semicolons.</returns>
    internal static string Reasons(this Result result)
        => string.Join("; ", result.Messages.Select(m => m.Message));
}
