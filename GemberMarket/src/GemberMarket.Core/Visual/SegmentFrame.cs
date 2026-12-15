namespace GemberMarket.Core.Visual;

/// <summary>One segment's traffic in one frame: what decorative traffic and the map colours follow.</summary>
/// <param name="Density">How full the road is, 0 (empty) to 1 (bumper to bumper).</param>
/// <param name="SpeedFactor">Speed as a share of free flow, above 0 up to 1.</param>
/// <param name="Congestion">The map colour: 0 free flow, 1 busy, 2 slow, 3 jammed.</param>
public readonly record struct SegmentFrame(double Density, double SpeedFactor, int Congestion)
{
    /// <summary>An empty road at free-flow speed.</summary>
    public static readonly SegmentFrame Free = new(0, 1, 0);
}
