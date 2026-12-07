using System.Threading.Channels;

namespace GemberFit.Api.Model;

/// <summary>
/// Passes requests for a run to the <see cref="ModelRunner"/>, which waits until no request has
/// come for <see cref="ModelSchedule.Delay"/>.
/// </summary>
/// <remarks>Thread safe: handlers on any request thread call <see cref="Request"/>.</remarks>
public sealed class ModelTrigger : IModelTrigger
{
    private readonly Channel<bool> requests = Channel.CreateUnbounded<bool>(new UnboundedChannelOptions { SingleReader = true });
    private long lastRequestTicks;

    /// <summary>When the last request came, in UTC; <see cref="DateTimeOffset.MinValue"/> before the first.</summary>
    public DateTimeOffset LastRequest => new DateTimeOffset(Interlocked.Read(ref lastRequestTicks), TimeSpan.Zero);

    /// <inheritdoc />
    public void Request()
    {
        Interlocked.Exchange(ref lastRequestTicks, Clock.UtcNow().Ticks);
        requests.Writer.TryWrite(true);
    }

    /// <summary>Waits for a request.</summary>
    /// <param name="timeout">How long to wait at most.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>True when a request came, false when the time ran out.</returns>
    public async Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (requests.Reader.TryRead(out _))
        {
            return true;
        }

        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(timeout);
        try
        {
            await requests.Reader.ReadAsync(wait.Token);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
