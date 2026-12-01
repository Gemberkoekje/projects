namespace Kluskat.application.Commands;

/// <summary>
/// Moves a klus that was already done without the app, as if it was done now. Like a completion
/// entered on Beheer it is not logged as a <see cref="Voltooiing"/>: no XP, and maatjes do not see
/// it. It does count as a tap in the skip window, and takes the klus off the skipped list.
/// </summary>
public sealed class KlusAlGedaanHandler(IKlusRepository repository, ISessieStore sessies, ILogger<KlusAlGedaanHandler> logger)
{
    private readonly IKlusRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly ISessieStore sessies = sessies ?? throw new ArgumentNullException(nameof(sessies));
    private readonly ILogger<KlusAlGedaanHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The klus.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or the messages that stopped it.</returns>
    public Task<Result> HandleAsync(KlusAlGedaan command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return AlGedaanAsync(command, cancellationToken);
    }

    private async Task<Result> AlGedaanAsync(KlusAlGedaan command, CancellationToken cancellationToken)
    {
        var nu = Clock.UtcNow();
        var result = await KlusMutatie.UitvoerenAsync(repository, command.KlusId, klus => klus.Gedaan(nu, viaBeheer: true), cancellationToken);

        if (!result.IsValid)
        {
            logger.LogWarning("Klus {KlusId} al gedaan afgewezen: {Reden}", command.KlusId, result.Redenen());
            return result;
        }

        var sessie = (await sessies.LadenAsync(cancellationToken)).Actueel(nu);
        await sessies.OpslaanAsync(sessie.NaGedaan((Guid)(Uuid)command.KlusId, nu), cancellationToken);

        logger.LogInformation("Klus {KlusId} was al gedaan.", command.KlusId);
        return Result.OK;
    }
}
