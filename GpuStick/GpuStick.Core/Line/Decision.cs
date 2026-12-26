namespace GpuStick.Core.Line;

/// <summary>A verdict on a job.</summary>
/// <param name="Job">The job.</param>
/// <param name="Verdict">What it hears.</param>
public readonly record struct Decision(Job Job, Verdict Verdict);
