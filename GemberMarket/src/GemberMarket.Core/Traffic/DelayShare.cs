using GemberMarket.Core.Causes;

namespace GemberMarket.Core.Traffic;

/// <summary>Part of a delay put down to one cause (BUILD_BRIEF §5.4).</summary>
/// <param name="Cause">The cause.</param>
/// <param name="IncidentId">The incident behind it, or empty when the cause has none.</param>
/// <param name="Seconds">The seconds of delay; trip variation can be negative (a quicker trip than typical).</param>
public readonly record struct DelayShare(CauseKind Cause, string IncidentId, double Seconds);
