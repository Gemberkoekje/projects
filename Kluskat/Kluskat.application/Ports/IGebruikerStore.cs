namespace Kluskat.application.Ports;

/// <summary>Keeps the <see cref="Gebruiker"/> documents, which belong to no household.</summary>
public interface IGebruikerStore
{
    /// <summary>The account a sign-in opens.</summary>
    /// <param name="login">The sign-in, as <c>provider:subject</c>.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The account, or a message when no account carries this sign-in.</returns>
    Task<Result<Gebruiker>> MetLoginAsync(string login, CancellationToken cancellationToken = default);

    /// <summary>An account by its id.</summary>
    /// <param name="id">The account.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The account, or a message when there is none.</returns>
    Task<Result<Gebruiker>> LadenAsync(GebruikerId id, CancellationToken cancellationToken = default);

    /// <summary>The owner's account.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The owner, or a message when there is none yet.</returns>
    Task<Result<Gebruiker>> EigenaarAsync(CancellationToken cancellationToken = default);

    /// <summary>Every account.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The accounts, in no particular order.</returns>
    Task<IReadOnlyList<Gebruiker>> AlleAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores an account, replacing the stored one.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes once stored.</returns>
    Task OpslaanAsync(Gebruiker gebruiker, CancellationToken cancellationToken = default);

    /// <summary>The accounts that share a list, the list's own account not included.</summary>
    /// <param name="lijst">The account whose list it is.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The housemates using that list, in no particular order.</returns>
    Task<IReadOnlyList<Gebruiker>> OpLijstAsync(GebruikerId lijst, CancellationToken cancellationToken = default);
}
