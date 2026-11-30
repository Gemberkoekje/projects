namespace Kluskat.application.Gebruikers;

/// <summary>
/// Using an invite: the one rule shared by signing in through a link and by an account that is
/// already signed in when it opens one. The two become maatjes and the link is spent.
/// </summary>
public sealed class Uitnodigingen(IUitnodigingStore uitnodigingen, IMaatschapStore maatschappen, ILogger<Uitnodigingen> logger)
{
    /// <summary>What someone with a spent, withdrawn or expired link is told.</summary>
    public const string WerktNietMeer = "Deze uitnodiging werkt niet meer. Vraag om een nieuwe.";

    private readonly IUitnodigingStore uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly IMaatschapStore maatschappen = maatschappen ?? throw new ArgumentNullException(nameof(maatschappen));
    private readonly ILogger<Uitnodigingen> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Uses an open invite for an account.</summary>
    /// <param name="gebruiker">The account that uses it.</param>
    /// <param name="uitnodiging">The invite.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message when the invite is not open or is the account's own.</returns>
    public Task<Result> AannemenAsync(Gebruiker gebruiker, Uitnodiging uitnodiging, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gebruiker);
        ArgumentNullException.ThrowIfNull(uitnodiging);

        return GebruikenAsync(gebruiker, uitnodiging, cancellationToken);
    }

    private async Task<Result> GebruikenAsync(Gebruiker gebruiker, Uitnodiging uitnodiging, CancellationToken cancellationToken)
    {
        var nu = Clock.UtcNow();

        if (uitnodiging.Status(nu) != UitnodigingStatus.Open)
        {
            return Result.WithMessages(ValidationMessage.Error(WerktNietMeer));
        }

        if (uitnodiging.Van == gebruiker.Id)
        {
            return Result.WithMessages(ValidationMessage.Error("Dit is je eigen uitnodiging. Stuur hem door aan wie je wilt uitnodigen."));
        }

        var bestaand = await maatschappen.VanAsync(gebruiker.GebruikerId, cancellationToken);
        if (!bestaand.Any(m => m.Met(uitnodiging.Van)))
        {
            await maatschappen.ToevoegenAsync(new Maatschap { Id = Guid.NewGuid(), A = uitnodiging.Van, B = gebruiker.Id, Sinds = nu }, cancellationToken);
        }

        await uitnodigingen.OpslaanAsync(uitnodiging with { GebruiktDoor = gebruiker.Id, GebruiktOp = nu }, cancellationToken);
        logger.LogInformation("Uitnodiging van {Van} gebruikt door {GebruikerId}; ze zijn nu maatjes.", uitnodiging.Van, gebruiker.Id);
        return Result.OK;
    }
}
