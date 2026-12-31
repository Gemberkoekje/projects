namespace Klaverjas.application.Commands;

/// <summary>Stores the rules and keeps the text before them, so one wrong save is never the end of it.</summary>
public sealed class SpelregelsOpslaanHandler(IInstellingenStore instellingen, ILogger<SpelregelsOpslaanHandler> logger)
{
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));
    private readonly ILogger<SpelregelsOpslaanHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The new text.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or an error for an empty text.</returns>
    public Task<Result> HandleAsync(SpelregelsOpslaan command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return OpslaanAsync(command, cancellationToken);
    }

    private async Task<Result> OpslaanAsync(SpelregelsOpslaan command, CancellationToken cancellationToken)
    {
        var nieuw = SpelregelsTekst.Schoon(command.Tekst);
        if (nieuw.Length == 0)
        {
            return Result.WithMessages(ValidationMessage.Error("Het vak met de spelregels was leeg. Er is niets veranderd: de oude tekst staat er weer."));
        }

        var oud = await instellingen.LadenAsync(cancellationToken);

        // Saving the same text twice must not push the real previous one out.
        if (nieuw != oud.Spelregels)
        {
            await instellingen.OpslaanAsync(oud with { Spelregels = nieuw, VorigeSpelregels = oud.Spelregels }, cancellationToken);
            logger.LogInformation("Spelregels gewijzigd.");
        }

        return Result.OK;
    }
}
