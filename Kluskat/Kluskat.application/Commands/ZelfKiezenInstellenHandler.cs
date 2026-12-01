namespace Kluskat.application.Commands;

/// <summary>Stores whether the klus screen offers a choice of klussen or one at a time.</summary>
public sealed class ZelfKiezenInstellenHandler(IProfielStore profielen, ILogger<ZelfKiezenInstellenHandler> logger)
{
    private readonly IProfielStore profielen = profielen ?? throw new ArgumentNullException(nameof(profielen));
    private readonly ILogger<ZelfKiezenInstellenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">On or off.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK.</returns>
    public Task<Result> HandleAsync(ZelfKiezenInstellen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return InstellenAsync(command, cancellationToken);
    }

    private async Task<Result> InstellenAsync(ZelfKiezenInstellen command, CancellationToken cancellationToken)
    {
        var profiel = await profielen.LadenAsync(cancellationToken);
        await profielen.OpslaanAsync(profiel with { ZelfKiezen = command.Aan }, cancellationToken);

        logger.LogInformation("Zelf kiezen staat nu {Aan}.", command.Aan ? "aan" : "uit");
        return Result.OK;
    }
}
