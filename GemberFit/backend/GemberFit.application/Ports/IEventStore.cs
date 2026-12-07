namespace GemberFit.application.Ports;

/// <summary>Keeps the training events the phone sends (PLAN.md D43), each by the phone's id.</summary>
public interface IEventStore
{
    /// <summary>Stores events; one with a stored id replaces it, so a resend changes nothing.</summary>
    /// <param name="events">The events, checked.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>OK, or why they could not be stored.</returns>
    Task<Result> SaveAsync(TrainingEvents events, CancellationToken cancellationToken = default);

    /// <summary>Every stored event: what plans are made from (D45).</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>All session logs and "Ik voel me weer goed" events.</returns>
    Task<TrainingEvents> HistoryAsync(CancellationToken cancellationToken = default);
}
