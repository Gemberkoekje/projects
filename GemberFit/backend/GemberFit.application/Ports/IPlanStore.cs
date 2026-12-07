namespace GemberFit.application.Ports;

/// <summary>Keeps one plan per local day (PLAN.md D40).</summary>
public interface IPlanStore
{
    /// <summary>The plan of a day.</summary>
    /// <param name="date">The local day.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The plan, or an error when that day has none.</returns>
    Task<Result<Plan>> GetAsync(DateOnly date, CancellationToken cancellationToken = default);

    /// <summary>Stores a day's plan, replacing the one before.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>OK, or why it could not be stored.</returns>
    Task<Result> SaveAsync(Plan plan, CancellationToken cancellationToken = default);
}
