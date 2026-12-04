namespace Kluskat.application.Commands;

/// <summary>Stops sharing a list with a housemate, from either side (see <see cref="Huisgenoten"/>).</summary>
public sealed class DelenStoppenHandler(Huisgenoten huisgenoten)
{
    private readonly Huisgenoten huisgenoten = huisgenoten ?? throw new ArgumentNullException(nameof(huisgenoten));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The housemate.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message when the two do not share a list.</returns>
    public Task<Result> HandleAsync(DelenStoppen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return huisgenoten.StoppenAsync(command.Huisgenoot, cancellationToken);
    }
}
