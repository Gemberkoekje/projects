namespace GemberMarket.Core.Visual;

/// <summary>
/// The track contract (BUILD_BRIEF §5.7): preallocated arrays a frame source fills once per frame and
/// the world reads in one go. Vehicle i is <see cref="VehicleInfos"/>[i]; segment i is the
/// <see cref="Map.RoadMap"/>'s segment i. Filling never allocates.
/// </summary>
public sealed class FrameBuffer
{
    private readonly VehicleFrame[] vehicles;
    private readonly SegmentFrame[] segments;

    /// <summary>Creates a buffer for a fixed set of vehicles on a map.</summary>
    /// <param name="vehicleInfos">The vehicles, in buffer order.</param>
    /// <param name="segmentCount">The map's segment count.</param>
    public FrameBuffer(IReadOnlyList<VehicleInfo> vehicleInfos, int segmentCount)
    {
        ArgumentNullException.ThrowIfNull(vehicleInfos);
        ArgumentOutOfRangeException.ThrowIfNegative(segmentCount);
        VehicleInfos = vehicleInfos;
        vehicles = new VehicleFrame[vehicleInfos.Count];
        segments = new SegmentFrame[segmentCount];
        segments.AsSpan().Fill(SegmentFrame.Free);
    }

    /// <summary>The vehicles, in buffer order.</summary>
    public IReadOnlyList<VehicleInfo> VehicleInfos { get; }

    /// <summary>The game time of the last fill, in game seconds since the scenario's first midnight.</summary>
    public double Time { get; set; }

    /// <summary>Each vehicle this frame, one per <see cref="VehicleInfos"/> entry.</summary>
    public Span<VehicleFrame> Vehicles => vehicles;

    /// <summary>Each segment's traffic this frame, one per map segment.</summary>
    public Span<SegmentFrame> Segments => segments;
}
