namespace GpuStick.Core.Line;

/// <summary>What will happen to a job in line, if everybody keeps to their estimate.</summary>
/// <param name="Job">The job.</param>
/// <param name="Start">When it starts. It means nothing for a job that waits for the user.</param>
/// <param name="IsThere">Whether it goes to the second PC.</param>
public readonly record struct ExpectedJob(Job Job, DateTimeOffset Start, bool IsThere);
