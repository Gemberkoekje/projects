namespace GpuStick.Core;

/// <summary>The GPU usage of the last minutes, for the graph. Not thread safe.</summary>
/// <param name="span">How far back the history goes.</param>
public sealed class UsageHistory(TimeSpan span)
{
    private readonly Queue<(DateTimeOffset At, double Percent)> samples = new();

    /// <summary>Adds a sample and drops the ones that have become too old.</summary>
    /// <param name="at">When the usage was read.</param>
    /// <param name="percent">The usage, 0 to 100.</param>
    public void Add(DateTimeOffset at, double percent)
    {
        samples.Enqueue((at, Math.Clamp(percent, 0, 100)));
        while (samples.Peek().At < at - span)
        {
            samples.Dequeue();
        }
    }

    /// <summary>Gives the points of the graph, oldest first.</summary>
    /// <param name="now">The time at the right-hand edge.</param>
    /// <returns>Points with X from 0 (the oldest moment) to 1 (now) and Y from 0 (idle) to 1 (fully used).</returns>
    public IReadOnlyList<UsagePoint> Points(DateTimeOffset now)
        => [.. samples.Where(s => s.At >= now - span && s.At <= now).Select(s => new UsagePoint(1 - ((now - s.At) / span), s.Percent / 100))];
}
