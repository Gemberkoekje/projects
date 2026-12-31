namespace Klaverjas.application.Commands;

/// <summary>Swaps the rules with the text before them; doing it again swaps them back.</summary>
public sealed class SpelregelsTerughalenHandler(IInstellingenStore instellingen, ILogger<SpelregelsTerughalenHandler> logger)
{
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));
    private readonly ILogger<SpelregelsTerughalenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or an error when there is no text before this one.</returns>
    public Task<Result> HandleAsync(SpelregelsTerughalen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return TerughalenAsync(cancellationToken);
    }

    private async Task<Result> TerughalenAsync(CancellationToken cancellationToken)
    {
        var oud = await instellingen.LadenAsync(cancellationToken);
        if (oud.VorigeSpelregels.Length == 0)
        {
            return Result.WithMessages(ValidationMessage.Error("Er is geen vorige tekst om terug te halen."));
        }

        await instellingen.OpslaanAsync(oud with { Spelregels = oud.VorigeSpelregels, VorigeSpelregels = oud.Spelregels }, cancellationToken);

        logger.LogInformation("Vorige spelregels teruggehaald.");
        return Result.OK;
    }
}
