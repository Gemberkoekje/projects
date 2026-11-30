namespace Kluskat.application.Commands;

/// <summary>Remembers, on each of the current account's pairs, that it looked at the maatje page now.</summary>
public sealed class MaatjesGezienHandler(HuidigHuishouden huishouden, IMaatschapStore maatschappen)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IMaatschapStore maatschappen = maatschappen ?? throw new ArgumentNullException(nameof(maatschappen));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK.</returns>
    public Task<Result> HandleAsync(MaatjesGezien command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return GezienAsync(cancellationToken);
    }

    private async Task<Result> GezienAsync(CancellationToken cancellationToken)
    {
        var ik = (Guid)(Uuid)huishouden.Gebruiker;
        var nu = Clock.UtcNow();

        foreach (var maatschap in await maatschappen.VanAsync(huishouden.Gebruiker, cancellationToken))
        {
            await maatschappen.OpslaanAsync(maatschap.Gezien(ik, nu), cancellationToken);
        }

        return Result.OK;
    }
}
