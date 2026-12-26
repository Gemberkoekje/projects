namespace GpuStick.App.Gpu;

/// <summary>Everything the window shows about the GPU.</summary>
internal sealed record GpuStatus
{
    /// <summary>The latest reading, or why there is none.</summary>
    public required Result<GpuReading> Reading { get; init; }

    /// <summary>The usage graph, oldest point first.</summary>
    public required IReadOnlyList<UsagePoint> History { get; init; }

    /// <summary>The busiest programs. Empty while nobody is looking.</summary>
    public required IReadOnlyList<ProgramUsage> Programs { get; init; }
}
