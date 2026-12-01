namespace Kluskat.application.Ports;

/// <summary>Keeps the <see cref="Vasthouding"/> documents of the current household's list.</summary>
public interface IVasthoudingStore
{
    /// <summary>Every hold on the list, expired ones included.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The holds, in no particular order.</returns>
    Task<IReadOnlyList<Vasthouding>> AlleAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces everything held for one account with a new set (empty to let go of all).</summary>
    /// <param name="door">The account.</param>
    /// <param name="nieuw">Its new holds.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes once stored.</returns>
    Task VervangenAsync(GebruikerId door, IReadOnlyList<Vasthouding> nieuw, CancellationToken cancellationToken = default);
}
