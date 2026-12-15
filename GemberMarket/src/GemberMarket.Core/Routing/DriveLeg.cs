using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Routing;

/// <summary>One segment as it was driven: when, how long against free flow, and why.</summary>
/// <param name="Arc">The arc driven.</param>
/// <param name="Segment">Its segment.</param>
/// <param name="Enter">Game seconds on entering.</param>
/// <param name="Exit">Game seconds on leaving.</param>
/// <param name="FreeFlowSeconds">What it takes on an empty road.</param>
/// <param name="Delay">The time beyond free flow, by cause.</param>
public readonly record struct DriveLeg(int Arc, int Segment, int Enter, int Exit, double FreeFlowSeconds, DelaySplit Delay);
