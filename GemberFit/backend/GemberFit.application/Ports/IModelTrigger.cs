namespace GemberFit.application.Ports;

/// <summary>
/// Asks for the model to run soon (PLAN.md D31): a while after the last request, so a backfill of
/// many batches gives one run, not one per batch.
/// </summary>
public interface IModelTrigger
{
    /// <summary>Asks for a run; a later request moves it later.</summary>
    void Request();
}
