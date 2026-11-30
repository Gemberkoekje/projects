namespace Kluskat.application.Ports;

/// <summary>Keeps the <see cref="Maatschap"/> documents, which belong to no household.</summary>
public interface IMaatschapStore
{
    /// <summary>Every pair an account is in.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The pairs, oldest first.</returns>
    Task<IReadOnlyList<Maatschap>> VanAsync(GebruikerId gebruiker, CancellationToken cancellationToken = default);

    /// <summary>Stores a pair, replacing the stored one.</summary>
    /// <param name="maatschap">The pair.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes once stored.</returns>
    Task OpslaanAsync(Maatschap maatschap, CancellationToken cancellationToken = default);
}
