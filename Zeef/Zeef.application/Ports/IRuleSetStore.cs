namespace Zeef.application.Ports;

/// <summary>Keeps the one <see cref="RuleSet"/> of the software path.</summary>
public interface IRuleSetStore
{
    /// <summary>Loads the rules; the defaults until somebody saved some.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The rules.</returns>
    Task<RuleSet> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the rules.</summary>
    /// <param name="rules">The new rules.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task.</returns>
    Task SaveAsync(RuleSet rules, CancellationToken cancellationToken = default);
}
