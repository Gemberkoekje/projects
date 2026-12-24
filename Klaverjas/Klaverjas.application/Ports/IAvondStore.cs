namespace Klaverjas.application.Ports;

/// <summary>Keeps the evenings' results.</summary>
public interface IAvondStore
{
    /// <summary>Every entered evening, of every season.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The evenings, in no particular order.</returns>
    Task<IReadOnlyList<Avond>> AllesAsync(CancellationToken cancellationToken = default);

    /// <summary>One evening.</summary>
    /// <param name="datum">The evening's date.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The evening, or an error when it has not been entered.</returns>
    Task<Result<Avond>> LadenAsync(DateOnly datum, CancellationToken cancellationToken = default);

    /// <summary>Stores an evening. Replacing one keeps the previous version (D8).</summary>
    /// <param name="avond">The evening.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes once stored.</returns>
    Task OpslaanAsync(Avond avond, CancellationToken cancellationToken = default);

    /// <summary>The evenings Dad took out, with their results (D21).</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The removed evenings, in no particular order.</returns>
    Task<IReadOnlyList<WeggehaaldeAvond>> WeggehaaldAsync(CancellationToken cancellationToken = default);

    /// <summary>Takes an evening out and keeps it as removed, in one go.</summary>
    /// <param name="avond">The evening as it is kept.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once stored.</returns>
    Task WeghalenAsync(WeggehaaldeAvond avond, CancellationToken cancellationToken = default);

    /// <summary>Puts an evening back and no longer keeps it as removed, in one go.</summary>
    /// <param name="avond">The evening.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once stored.</returns>
    Task TerugzettenAsync(Avond avond, CancellationToken cancellationToken = default);
}
