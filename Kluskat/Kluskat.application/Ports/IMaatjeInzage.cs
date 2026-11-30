namespace Kluskat.application.Ports;

/// <summary>
/// The one read across households: what a maatje may see of another household. Only its completion
/// log (what was done on the klus screen: never what is left, never a skip) and its outfit.
/// </summary>
/// <remarks>
/// Read-only, and only for maatjes: every caller checks the <see cref="Maatschap"/> first. All other
/// stores see the current household only.
/// </remarks>
public interface IMaatjeInzage
{
    /// <summary>A maatje's completion log.</summary>
    /// <param name="maatje">The maatje's account.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>Every completion, in no particular order.</returns>
    Task<IReadOnlyList<Voltooiing>> VoltooiingenAsync(GebruikerId maatje, CancellationToken cancellationToken = default);

    /// <summary>A maatje's stored choices, for what their animal wears.</summary>
    /// <param name="maatje">The maatje's account.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The profile, or a fresh one when there is none.</returns>
    Task<Profiel> ProfielAsync(GebruikerId maatje, CancellationToken cancellationToken = default);
}
