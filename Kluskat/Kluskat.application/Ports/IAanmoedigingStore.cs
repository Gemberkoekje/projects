namespace Kluskat.application.Ports;

/// <summary>Keeps the <see cref="Aanmoediging"/> documents, which belong to no household.</summary>
public interface IAanmoedigingStore
{
    /// <summary>Every cheer one account gave another.</summary>
    /// <param name="van">The cheerer.</param>
    /// <param name="voor">The account cheered for.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The cheers, in no particular order.</returns>
    Task<IReadOnlyList<Aanmoediging>> GegevenAsync(GebruikerId van, GebruikerId voor, CancellationToken cancellationToken = default);

    /// <summary>The cheers an account has not said "Dank je" for yet.</summary>
    /// <param name="voor">The account cheered for.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The cheers, newest first.</returns>
    Task<IReadOnlyList<Aanmoediging>> NieuwVoorAsync(GebruikerId voor, CancellationToken cancellationToken = default);

    /// <summary>Stores cheers, replacing stored ones with the same id.</summary>
    /// <param name="aanmoedigingen">The cheers.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes once stored.</returns>
    Task OpslaanAsync(IReadOnlyCollection<Aanmoediging> aanmoedigingen, CancellationToken cancellationToken = default);
}
