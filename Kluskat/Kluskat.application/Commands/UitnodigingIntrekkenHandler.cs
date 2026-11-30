namespace Kluskat.application.Commands;

/// <summary>Withdraws an open invite of the current household's account.</summary>
public sealed class UitnodigingIntrekkenHandler(
    HuidigHuishouden huishouden,
    IUitnodigingStore uitnodigingen,
    ILogger<UitnodigingIntrekkenHandler> logger)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IUitnodigingStore uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly ILogger<UitnodigingIntrekkenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The invite.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message when it is not this account's open invite.</returns>
    public Task<Result> HandleAsync(UitnodigingIntrekken command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return IntrekkenAsync(command, cancellationToken);
    }

    private async Task<Result> IntrekkenAsync(UitnodigingIntrekken command, CancellationToken cancellationToken)
    {
        var uitnodiging = await uitnodigingen.LadenAsync(command.Token, cancellationToken);
        var nu = Clock.UtcNow();

        if (!uitnodiging.IsValid
            || uitnodiging.Value.Van != (Guid)(Uuid)huishouden.Gebruiker
            || uitnodiging.Value.Status(nu) != UitnodigingStatus.Open)
        {
            return Result.WithMessages(ValidationMessage.Error("Die uitnodiging is al niet meer open."));
        }

        await uitnodigingen.OpslaanAsync(uitnodiging.Value with { IngetrokkenOp = nu }, cancellationToken);
        logger.LogInformation("Uitnodiging ingetrokken door {GebruikerId}.", uitnodiging.Value.Van);
        return Result.OK;
    }
}
