namespace Kluskat.application.Commands;

/// <summary>
/// Makes an invite for the current household's account. Everyone may invite, but only the owner's
/// links make new accounts: anyone else's link only makes maatjes of an account Kluskat already knows
/// (see <see cref="AanmeldenHandler"/>), so nobody but the owner lets a new person in. While an
/// invite is still open, that one is handed out again rather than a second link.
/// </summary>
public sealed class UitnodigingMakenHandler(
    HuidigHuishouden huishouden,
    IGebruikerStore gebruikers,
    IUitnodigingStore uitnodigingen,
    ILogger<UitnodigingMakenHandler> logger)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IUitnodigingStore uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly ILogger<UitnodigingMakenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The open invite, or a message when the account is gone.</returns>
    public Task<Result<Uitnodiging>> HandleAsync(UitnodigingMaken command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return MakenAsync(cancellationToken);
    }

    private async Task<Result<Uitnodiging>> MakenAsync(CancellationToken cancellationToken)
    {
        var gebruiker = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        if (!gebruiker.IsValid)
        {
            return Result.WithMessages<Uitnodiging>(gebruiker.Messages);
        }

        var nu = Clock.UtcNow();
        var open = (await uitnodigingen.VanAsync(huishouden.Gebruiker, cancellationToken)).FirstOrDefault(u => u.Status(nu) == UitnodigingStatus.Open);
        if (open is not null)
        {
            return open;
        }

        var nieuw = Uitnodiging.Nieuw(huishouden.Gebruiker, nu);
        await uitnodigingen.OpslaanAsync(nieuw, cancellationToken);
        logger.LogInformation("Uitnodiging gemaakt door {GebruikerId}, geldig tot {VerlooptOp:u}.", nieuw.Van, nieuw.VerlooptOp);
        return nieuw;
    }
}
