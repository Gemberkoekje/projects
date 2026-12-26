namespace GpuStick.Core;

/// <summary>A point of the usage graph.</summary>
/// <param name="X">The time, from 0 (oldest) to 1 (now).</param>
/// <param name="Y">The usage, from 0 (idle) to 1 (fully used).</param>
public readonly record struct UsagePoint(double X, double Y);
