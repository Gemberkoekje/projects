namespace Kluskat.application.Commands;

/// <summary>
/// Changes the current account's animal or coat. Level, trophies and outfit stay: they come from the
/// completion log and the profile, not from the animal.
/// </summary>
public sealed class UiterlijkKiezenHandler(
    HuidigHuishouden huishouden,
    IGebruikerStore gebruikers,
    ILogger<UiterlijkKiezenHandler> logger)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly ILogger<UiterlijkKiezenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The animal and/or coat.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The updated account, or a message when the animal cannot have that coat.</returns>
    public Task<Result<Gebruiker>> HandleAsync(UiterlijkKiezen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return KiezenAsync(command, cancellationToken);
    }

    private async Task<Result<Gebruiker>> KiezenAsync(UiterlijkKiezen command, CancellationToken cancellationToken)
    {
        var gebruiker = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        if (!gebruiker.IsValid)
        {
            return gebruiker;
        }

        var huidigDier = gebruiker.Value.Dier == Dier.None ? Dier.Kat : gebruiker.Value.Dier;
        var dier = command.Dier == Dier.None ? huidigDier : command.Dier;
        var vacht = command.Vacht == Vacht.None ? Vachten.NaWissel(dier, gebruiker.Value.Vacht) : command.Vacht;

        if (!Vachten.Past(dier, vacht))
        {
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error(dier == Dier.Konijn ? "Die vacht heeft een konijn niet." : "Die vacht heeft een kat niet."));
        }

        var bijgewerkt = gebruiker.Value with { Dier = dier, Vacht = vacht };
        await gebruikers.OpslaanAsync(bijgewerkt, cancellationToken);
        logger.LogInformation("Account {GebruikerId} is nu een {Dier} met vacht {Vacht}.", bijgewerkt.Id, dier, vacht);
        return bijgewerkt;
    }
}
