namespace Klaverjas.application.Commands;

/// <summary>Puts a removed evening back as it was (D21), unless that evening has been entered again since.</summary>
public sealed class AvondTerugzettenHandler(
    IAvondStore avonden,
    ISpelerStore spelers,
    IInstellingenStore instellingen,
    ILogger<AvondTerugzettenHandler> logger)
{
    private readonly IAvondStore avonden = avonden ?? throw new ArgumentNullException(nameof(avonden));
    private readonly ISpelerStore spelers = spelers ?? throw new ArgumentNullException(nameof(spelers));
    private readonly IInstellingenStore instellingen = instellingen ?? throw new ArgumentNullException(nameof(instellingen));
    private readonly ILogger<AvondTerugzettenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">Which evening.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or why not.</returns>
    public Task<Result> HandleAsync(AvondTerugzetten command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return TerugzettenAsync(command, cancellationToken);
    }

    private async Task<Result> TerugzettenAsync(AvondTerugzetten command, CancellationToken cancellationToken)
    {
        var weggehaald = (await avonden.WeggehaaldAsync(cancellationToken)).FirstOrDefault(a => a.Datum == command.Datum);
        if (weggehaald is null)
        {
            return Result.WithMessages(ValidationMessage.Error("Die avond is niet weggehaald, of al teruggezet."));
        }

        if ((await avonden.LadenAsync(command.Datum, cancellationToken)).IsValid)
        {
            return Result.WithMessages(ValidationMessage.Error("Die avond is intussen opnieuw ingevuld. Terugzetten zou de nieuwe uitslag overschrijven."));
        }

        if ((await instellingen.LadenAsync(cancellationToken)).IsGeenSpeelavond(command.Datum))
        {
            return Result.WithMessages(ValidationMessage.Error("Op die avond wordt niet geklaverjast (zie Instellingen)."));
        }

        // A substitute removed in the meantime left every evening, and so this one too.
        var bestaan = (await spelers.AllesAsync(cancellationToken)).Select(s => s.Id).ToHashSet();
        var avond = Avond.Van(weggehaald.Datum, weggehaald.Uitslagen.Where(u => bestaan.Contains(u.SpelerId)));

        await avonden.TerugzettenAsync(avond, cancellationToken);

        logger.LogInformation("Avond van {Datum} teruggezet, met {Aantal} spelers.", command.Datum, avond.Uitslagen.Count);
        return Result.OK;
    }
}
