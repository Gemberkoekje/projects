namespace Kluskat.application.Commands;

/// <summary>
/// Finds the account behind a sign-in. A known sign-in opens its account. An unknown one opens the
/// owner's account only when it brings the owner's address and the provider vouches for it; the
/// sign-in is then remembered, so the address never matters again. An unknown sign-in through an
/// open invite makes a new account, a household of its own. Anyone else is turned away: Kluskat is
/// invite only.
/// </summary>
public sealed class AanmeldenHandler(
    IGebruikerStore gebruikers,
    IUitnodigingStore uitnodigingStore,
    Uitnodigingen uitnodigingen,
    ILogger<AanmeldenHandler> logger)
{
    /// <summary>What someone without an account is told.</summary>
    public const string NietUitgenodigd = "Dit account kent Kluskat nog niet. Kluskat is alleen op uitnodiging.";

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
            // or your own changes nothing about signing in.
            if (uitnodiging.IsValid)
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
