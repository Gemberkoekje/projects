namespace Kluskat.application.Commands;

/// <summary>
/// Creates the owner's account on the first start, and keeps its address in line with the config
/// after that. The address only matters until the owner's first Google sign-in is linked; changing
/// it later lets one more Google account link to the owner.
/// </summary>
public sealed class EigenaarVastleggenHandler(IGebruikerStore gebruikers, ILogger<EigenaarVastleggenHandler> logger)
{
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly ILogger<EigenaarVastleggenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The owner's address.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The owner, or a message when no address was given.</returns>
    public Task<Result<Gebruiker>> HandleAsync(EigenaarVastleggen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return VastleggenAsync(command, cancellationToken);
    }

    private async Task<Result<Gebruiker>> VastleggenAsync(EigenaarVastleggen command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Email))
        {
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error("Geen adres voor de eigenaar opgegeven."));
        }

        var email = command.Email.Trim();
        var bestaand = await gebruikers.EigenaarAsync(cancellationToken);

        if (!bestaand.IsValid)
        {
            var nieuw = new Gebruiker
            {
                Id = Guid.NewGuid(),
                Email = email,
                IsEigenaar = true,
                AangemaaktOp = Clock.UtcNow(),
                Dier = Dier.Kat,
            };

            await gebruikers.OpslaanAsync(nieuw, cancellationToken);
            logger.LogInformation("Account van de eigenaar aangemaakt: {GebruikerId}.", nieuw.Id);
            return nieuw;
        }

        // The owner kept the cat from before there was a choice.
        var dier = bestaand.Value.Dier == Dier.None ? Dier.Kat : bestaand.Value.Dier;

        if (string.Equals(bestaand.Value.Email, email, StringComparison.Ordinal) && dier == bestaand.Value.Dier)
        {
            return bestaand;
        }

        var bijgewerkt = bestaand.Value with { Email = email, Dier = dier };
        await gebruikers.OpslaanAsync(bijgewerkt, cancellationToken);
        logger.LogInformation("Account van de eigenaar {GebruikerId} bijgewerkt (adres uit de configuratie, dier {Dier}).", bijgewerkt.Id, bijgewerkt.Dier);
        return bijgewerkt;
    }
}
