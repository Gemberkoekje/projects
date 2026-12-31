namespace Klaverjas.application.Commands;

/// <summary>Turns the member list on or off for the players. The members' details are not touched.</summary>
public sealed class LedenlijstZettenHandler(IInstellingenStore instellingen, ILogger<LedenlijstZettenHandler> logger)
{
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));
    private readonly ILogger<LedenlijstZettenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">On or off.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, also when the list was already so.</returns>
    public Task<Result> HandleAsync(LedenlijstZetten command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return ZettenAsync(command, cancellationToken);
    }

    private async Task<Result> ZettenAsync(LedenlijstZetten command, CancellationToken cancellationToken)
    {
        var oud = await instellingen.LadenAsync(cancellationToken);
        await instellingen.OpslaanAsync(oud with { LedenlijstAan = command.Aan }, cancellationToken);

        logger.LogInformation("Ledenlijst voor de spelers aan: {Aan}.", command.Aan);
        return Result.OK;
    }
}
