namespace Kluskat.application.Commands;

/// <summary>
/// Puts the current account's sticker on a maatje's done klus: only a maatje's, only one that is on
/// their card (the last week, done on the klus screen, not taken back). A second tap replaces it.
/// </summary>
public sealed class AanmoedigenHandler(
    HuidigHuishouden huishouden,
    IMaatschapStore maatschappen,
    Maatjesbeelden beelden,
    IAanmoedigingStore aanmoedigingen,
    ILogger<AanmoedigenHandler> logger)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IMaatschapStore maatschappen = maatschappen ?? throw new ArgumentNullException(nameof(maatschappen));
    private readonly Maatjesbeelden beelden = beelden ?? throw new ArgumentNullException(nameof(beelden));
    private readonly IAanmoedigingStore aanmoedigingen = aanmoedigingen ?? throw new ArgumentNullException(nameof(aanmoedigingen));
    private readonly ILogger<AanmoedigenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The maatje, the completion and the sticker.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message when it is not a maatje's klus on their card.</returns>
    public Task<Result> HandleAsync(Aanmoedigen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return AanmoedigenAsync(command, cancellationToken);
    }

    private async Task<Result> AanmoedigenAsync(Aanmoedigen command, CancellationToken cancellationToken)
    {
        if (command.Sticker == Sticker.None)
        {
            return Result.WithMessages(ValidationMessage.Error("Kies een sticker."));
        }

        var ik = (Guid)(Uuid)huishouden.Gebruiker;
        var paren = await maatschappen.VanAsync(huishouden.Gebruiker, cancellationToken);
        if (command.Maatje == ik || !paren.Any(m => m.Met(command.Maatje)))
        {
            return Result.WithMessages(ValidationMessage.Error("Je kunt alleen je maatjes aanmoedigen."));
        }

        var nu = Clock.UtcNow();
        var maatje = GebruikerId.Create((Uuid)command.Maatje);
        var beeld = await beelden.BeeldAsync(maatje, nu, cancellationToken);
        var voltooiing = beeld.IsValid ? beeld.Value.Recent.FirstOrDefault(v => v.Id == command.Voltooiing) : null;
        if (voltooiing is null)
        {
            return Result.WithMessages(ValidationMessage.Error("Dit klusje is niet (meer) te zien."));
        }

        var bestaand = (await aanmoedigingen.GegevenAsync(huishouden.Gebruiker, maatje, cancellationToken)).FirstOrDefault(a => a.VoltooiingId == voltooiing.Id);
        var aanmoediging = bestaand is null
            ? new Aanmoediging { Id = Guid.NewGuid(), Van = ik, Voor = command.Maatje, VoltooiingId = voltooiing.Id, KlusNaam = voltooiing.Naam, Sticker = command.Sticker, Op = nu }
            : bestaand with { Sticker = command.Sticker, Op = nu };

        await aanmoedigingen.OpslaanAsync([aanmoediging], cancellationToken);
        logger.LogInformation("{Van} moedigde {Voor} aan met {Sticker}.", ik, command.Maatje, command.Sticker);
        return Result.OK;
    }
}
