namespace Kluskat.application.Ports;

/// <summary>Keeps the <see cref="Uitnodiging"/> documents, which belong to no household.</summary>
public interface IUitnodigingStore
{
    /// <summary>The invite behind a token.</summary>
    /// <param name="token">The token from the link.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The invite, or a message when there is none.</returns>
    Task<Result<Uitnodiging>> LadenAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>Every invite an account made, in any state.</summary>
    /// <param name="van">The inviter.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The invites, newest first.</returns>
    Task<IReadOnlyList<Uitnodiging>> VanAsync(GebruikerId van, CancellationToken cancellationToken = default);

    /// <summary>Stores an invite, replacing the stored one.</summary>
    /// <param name="uitnodiging">The invite.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes once stored.</returns>
    Task OpslaanAsync(Uitnodiging uitnodiging, CancellationToken cancellationToken = default);
}
