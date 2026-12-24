namespace Klaverjas.application.Commands;

/// <summary>
/// Takes an evening out of the season (D21), such as one entered by mistake. Its results are kept, so
/// it can always be put back. The players keep seeing the standings online until Dad replaces them.
/// </summary>
public sealed class AvondWeghalenHandler(IAvondStore avonden, ILogger<AvondWeghalenHandler> logger)
{
    private readonly IAvondStore avonden = avonden ?? throw new ArgumentNullException(nameof(avonden));
    private readonly ILogger<AvondWeghalenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">Which evening.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or an error when that evening is not entered.</returns>
    public Task<Result> HandleAsync(AvondWeghalen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return WeghalenAsync(command, cancellationToken);
    }

    private async Task<Result> WeghalenAsync(AvondWeghalen command, CancellationToken cancellationToken)
    {
        var geladen = await avonden.LadenAsync(command.Datum, cancellationToken);
        if (!geladen.IsValid)
        {
            return Result.WithMessages(geladen.Messages);
        }

        await avonden.WeghalenAsync(WeggehaaldeAvond.Van(geladen.Value, Clock.UtcNow()), cancellationToken);

        logger.LogInformation("Avond van {Datum} weggehaald, met {Aantal} spelers.", command.Datum, geladen.Value.Uitslagen.Count);
        return Result.OK;
    }
}
