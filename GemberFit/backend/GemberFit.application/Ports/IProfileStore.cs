namespace GemberFit.application.Ports;

/// <summary>Keeps the one profile the app sends (PLAN.md D30).</summary>
public interface IProfileStore
{
    /// <summary>The profile.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The profile; <see cref="Profile.Empty"/> before the app has sent one.</returns>
    Task<Profile> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the profile.</summary>
    /// <param name="profile">The new profile.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>OK, or why it could not be stored.</returns>
    Task<Result> SaveAsync(Profile profile, CancellationToken cancellationToken = default);
}
