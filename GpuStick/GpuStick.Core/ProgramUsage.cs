namespace GpuStick.Core;

/// <summary>What one program does with the GPU.</summary>
public sealed record ProgramUsage
{
    /// <summary>The name of the program.</summary>
    public required string Name { get; init; }

    /// <summary>How busy it keeps the GPU, 0 to 100.</summary>
    public required double UsagePercent { get; init; }

    /// <summary>GPU memory in bytes. Rough: Windows can count memory that programs share more than once.</summary>
    public required double Memory { get; init; }
}
