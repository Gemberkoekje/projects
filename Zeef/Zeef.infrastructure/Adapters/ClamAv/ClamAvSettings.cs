namespace Zeef.infrastructure.Adapters.ClamAv;

/// <summary>Where clamd listens, and its stream limit, read once in the composition root.</summary>
public sealed record ClamAvSettings
{
    /// <summary>The host, e.g. <c>clamav.zeef.svc.cluster.local</c>.</summary>
    public required string Host { get; init; }

    /// <summary>The TCP port; clamd's default is 3310.</summary>
    public int Port { get; init; } = 3310;

    /// <summary>
    /// clamd's <c>StreamMaxLength</c>: a larger file isn't sent, because clamd would drop the
    /// connection halfway (gembernodes <c>apps/zeef/clamav.yaml</c> sets 1000M).
    /// </summary>
    public long MaxStreamBytes { get; init; } = 1000L * 1024 * 1024;
}
