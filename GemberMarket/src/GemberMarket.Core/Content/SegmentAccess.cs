using GemberMarket.Core.Fleet;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>A segment's access rules (BUILD_BRIEF §6.2): size, power and the hours vehicles may enter.</summary>
public sealed record SegmentAccess
{
    /// <summary>No restrictions: every size, every power type, every hour.</summary>
    public static readonly SegmentAccess Open = new();

    /// <summary>The largest size class allowed in.</summary>
    public SizeClass MaxSize { get; init; } = SizeClass.L;

    /// <summary>Only zero-emission (electric) vehicles may enter.</summary>
    public bool ZeroEmissionOnly { get; init; }

    /// <summary>When vehicles may enter; empty means at every hour.</summary>
    public IReadOnlyList<TimeWindow> Hours { get; init; } = [];

    /// <summary>The night-noise rule: in these hours only quiet-certified vehicles may enter. Empty means no rule.</summary>
    public IReadOnlyList<TimeWindow> QuietHours { get; init; } = [];
}
