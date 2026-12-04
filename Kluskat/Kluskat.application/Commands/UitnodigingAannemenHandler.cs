namespace Kluskat.application.Commands;

/// <summary>Uses an invite for the current household's account: becomes maatjes, or shares the inviter's list.</summary>
public sealed class UitnodigingAannemenHandler(
    HuidigHuishouden huishouden,
    IGebruikerStore gebruikers,
    IUitnodigingStore uitnodigingStore,
    Uitnodigingen uitnodigingen,
    Huisgenoten huisgenoten)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IUitnodigingStore uitnodigingStore = uitnodigingStore ?? throw new ArgumentNullException(nameof(uitnodigingStore));
    private readonly Uitnodigingen uitnodigingen = uitnodigingen ?? throw new ArgumentNullException(nameof(uitnodigingen));
    private readonly Huisgenoten huisgenoten = huisgenoten ?? throw new ArgumentNullException(nameof(huisgenoten));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The invite.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message when the invite cannot be used.</returns>
    public Task<Result> HandleAsync(UitnodigingAannemen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return AannemenAsync(command, cancellationToken);
    }

    private async Task<Result> AannemenAsync(UitnodigingAannemen command, CancellationToken cancellationToken)
    {
        var gebruiker = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        var uitnodiging = await uitnodigingStore.LadenAsync(command.Token, cancellationToken);

        if (!gebruiker.IsValid || !uitnodiging.IsValid)
        {
            return Result.WithMessages(ValidationMessage.Error(Uitnodigingen.WerktNietMeer));
        }

        return uitnodiging.Value.Huisgenoot
            ? await huisgenoten.DelenAsync(uitnodiging.Value, cancellationToken)
            : await uitnodigingen.AannemenAsync(gebruiker.Value, uitnodiging.Value, cancellationToken);
    }
}
