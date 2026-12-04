namespace Kluskat.application.Commands;

/// <summary>
/// Holds the klussen on someone's screen for <see cref="Vasthouding.Duur"/>, so a housemate gets
/// different ones, replacing what was held for them before. Someone alone on a list writes nothing:
/// only a shared list needs holds.
/// </summary>
public sealed class KlussenVasthoudenHandler(HuidigHuishouden huishouden, IGebruikerStore gebruikers, IVasthoudingStore vasthoudingen)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IVasthoudingStore vasthoudingen = vasthoudingen ?? throw new ArgumentNullException(nameof(vasthoudingen));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The klussen on screen.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK.</returns>
    public Task<Result> HandleAsync(KlussenVasthouden command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return VasthoudenAsync(command, cancellationToken);
    }

    private async Task<Result> VasthoudenAsync(KlussenVasthouden command, CancellationToken cancellationToken)
    {
        if (!await IsGedeeldAsync(cancellationToken))
        {
            return Result.OK;
        }

        var ik = (Guid)(Uuid)huishouden.Gebruiker;
        var tot = Clock.UtcNow() + Vasthouding.Duur;
        await vasthoudingen.VervangenAsync(
            huishouden.Gebruiker,
            [.. command.Klussen.Distinct().Select(k => new Vasthouding { Id = (Guid)(Uuid)k, Door = ik, Tot = tot })],
            cancellationToken);

        return Result.OK;
    }

    private async Task<bool> IsGedeeldAsync(CancellationToken cancellationToken)
        => !huishouden.IsEigenLijst || (await gebruikers.OpLijstAsync(huishouden.Gebruiker, cancellationToken)).Count > 0;
}
