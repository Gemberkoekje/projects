namespace GemberFit.application.Ports;

/// <summary>Keeps what Health Connect sent: its records and the steps per hour.</summary>
public interface IHealthDataStore
{
    /// <summary>
    /// Stores one batch in a single transaction: records replace those with the same id, hours
    /// replace the same hour, and then the deleted ids go.
    /// </summary>
    /// <param name="batch">The batch.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>OK, or why it could not be stored.</returns>
    Task<Result> SaveAsync(HealthDataBatch batch, CancellationToken cancellationToken = default);

    /// <summary>For each kind of data: how much there is and how recent it is.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>One line per <see cref="RecordType"/> except <see cref="RecordType.None"/>.</returns>
    Task<IReadOnlyList<RecordTypeStatus>> StatusAsync(CancellationToken cancellationToken = default);

    /// <summary>Everything the model reads: all heart rate, sleep and steps, without deleted records.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The history.</returns>
    Task<HealthHistory> HistoryAsync(CancellationToken cancellationToken = default);
}
