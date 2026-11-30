namespace Kluskat.application.Commands;

/// <summary>Marks the current account's new cheers as seen, so the card goes away.</summary>
public sealed class AanmoedigingenGezienHandler(HuidigHuishouden huishouden, IAanmoedigingStore aanmoedigingen)
{
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IAanmoedigingStore aanmoedigingen = aanmoedigingen ?? throw new ArgumentNullException(nameof(aanmoedigingen));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK.</returns>
    public Task<Result> HandleAsync(AanmoedigingenGezien command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return GezienAsync(cancellationToken);
    }

    private async Task<Result> GezienAsync(CancellationToken cancellationToken)
    {
        var nu = Clock.UtcNow();
        var nieuw = await aanmoedigingen.NieuwVoorAsync(huishouden.Gebruiker, cancellationToken);

        if (nieuw.Count > 0)
        {
            await aanmoedigingen.OpslaanAsync([.. nieuw.Select(a => a with { Gezien = true, GezienOp = nu })], cancellationToken);
        }

        return Result.OK;
    }
}
