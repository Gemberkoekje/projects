namespace Kluskat.application.Commands;

/// <summary>
/// Finds the account behind a sign-in. A known sign-in opens its account. An unknown one opens the
/// owner's account only when it brings the owner's address and the provider vouches for it; the
/// sign-in is then remembered, so the address never matters again. An unknown sign-in through the
/// owner's open invite makes a new account, a household of its own; a maatje's invite only makes
/// maatjes of accounts that already exist. Anyone else is turned away: Kluskat is invite only, and
/// only the owner lets new people in.
/// </summary>
public sealed class AanmeldenHandler(
    IGebruikerStore gebruikers,
    IUitnodigingStore uitnodigingStore,
    Uitnodigingen uitnodigingen,
    ILogger<AanmeldenHandler> logger)
{
    /// <summary>What someone without an account is told.</summary>
    public const string NietUitgenodigd = "Dit account kent Kluskat nog niet. Kluskat is alleen op uitnodiging.";

    /// <summary>What someone without an account is told when the link is a housemate link.</summary>
    public const string AlleenVoorHuisgenoten = "Dit account kent Kluskat nog niet. Met deze link deel je een lijst met iemand, als je Kluskat al gebruikt; een nieuw account kan alleen met een uitnodiging van de eigenaar.";

    /// <summary>What someone without an account is told when the link is not the owner's.</summary>
    public const string AlleenVoorMaatjes = "Dit account kent Kluskat nog niet. Met deze link word je maatjes als je Kluskat al gebruikt; een nieuw account kan alleen met een uitnodiging van de eigenaar.";

    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IUitnodigingStore uitnodigingStore = uitnodigingStore ?? throw new ArgumentNullException(nameof(uitnodigingStore));
    private readonly Uitnodigingen uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly ILogger<AanmeldenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The sign-in.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The account, or a message when there is none for this sign-in.</returns>
    public Task<Result<Gebruiker>> HandleAsync(Aanmelden command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return AanmeldenAsync(command, cancellationToken);
    }

    private async Task<Result<Gebruiker>> AanmeldenAsync(Aanmelden command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Login))
        {
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error("De aanmelding gaf geen account mee. Probeer het opnieuw."));
        }

        var uitnodiging = string.IsNullOrWhiteSpace(command.Uitnodiging)
            ? Result.WithMessages<Uitnodiging>(ValidationMessage.Error("Geen uitnodiging."))
            : await uitnodigingStore.LadenAsync(command.Uitnodiging, cancellationToken);

        var bekend = await gebruikers.MetLoginAsync(command.Login, cancellationToken);
        if (bekend.IsValid)
        {
            // Following someone's link with an account of your own makes you maatjes; a spent link
            // or your own changes nothing about signing in. A housemate link waits on its page for
            // the choice: nothing is shared before "Lijst delen".
            if (uitnodiging.IsValid && !uitnodiging.Value.Huisgenoot)
            {
                await uitnodigingen.AannemenAsync(bekend.Value, uitnodiging.Value, cancellationToken);
            }

            return bekend;
        }

        var eigenaar = await gebruikers.EigenaarAsync(cancellationToken);
        if (eigenaar.IsValid && command.AdresBetrouwbaar && IsAdresVan(eigenaar.Value, command.Email))
        {
            var gekoppeld = eigenaar.Value with
            {
                Logins = [.. eigenaar.Value.Logins, command.Login],
                Naam = string.IsNullOrWhiteSpace(eigenaar.Value.Naam) ? command.Naam.Trim() : eigenaar.Value.Naam,
            };

            await gebruikers.OpslaanAsync(gekoppeld, cancellationToken);
            logger.LogInformation("Aanmelding {Login} gekoppeld aan de eigenaar {GebruikerId}.", command.Login, gekoppeld.Id);
            return gekoppeld;
        }

        if (uitnodiging.IsValid)
        {
            return await NieuwAccountAsync(command, uitnodiging.Value, cancellationToken);
        }

        logger.LogWarning("Aanmelding {Login} geweigerd: geen account en geen uitnodiging.", command.Login);
        return Result.WithMessages<Gebruiker>(ValidationMessage.Error(NietUitgenodigd));
    }

    private async Task<Result<Gebruiker>> NieuwAccountAsync(Aanmelden command, Uitnodiging uitnodiging, CancellationToken cancellationToken)
    {
        if (uitnodiging.Status(Clock.UtcNow()) != UitnodigingStatus.Open)
        {
            logger.LogWarning("Aanmelding {Login} geweigerd: de uitnodiging werkt niet meer.", command.Login);
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error(Uitnodigingen.WerktNietMeer));
        }

        if (uitnodiging.Huisgenoot)
        {
            logger.LogWarning("Aanmelding {Login} geweigerd: een huisgenootlink maakt geen account.", command.Login);
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error(AlleenVoorHuisgenoten));
        }

        var van = await gebruikers.LadenAsync(GebruikerId.Create((Uuid)uitnodiging.Van), cancellationToken);
        if (!van.IsValid || !van.Value.IsEigenaar)
        {
            logger.LogWarning("Aanmelding {Login} geweigerd: de uitnodiging van {Van} is alleen voor bestaande accounts.", command.Login, uitnodiging.Van);
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error(AlleenVoorMaatjes));
        }

        var nieuw = new Gebruiker
        {
            Id = Guid.NewGuid(),
            Logins = [command.Login],
            Email = command.Email.Trim(),
            Naam = command.Naam.Trim(),
            AangemaaktOp = Clock.UtcNow(),
        };

        await gebruikers.OpslaanAsync(nieuw, cancellationToken);
        logger.LogInformation("Nieuw account {GebruikerId} via een uitnodiging van {Van}.", nieuw.Id, uitnodiging.Van);

        var aangenomen = await uitnodigingen.AannemenAsync(nieuw, uitnodiging, cancellationToken);
        return aangenomen.IsValid ? nieuw : Result.WithMessages<Gebruiker>(aangenomen.Messages);
    }

    private static bool IsAdresVan(Gebruiker gebruiker, string email)
        => !string.IsNullOrWhiteSpace(email)
        && !string.IsNullOrWhiteSpace(gebruiker.Email)
        && string.Equals(email.Trim(), gebruiker.Email.Trim(), StringComparison.OrdinalIgnoreCase);
}
