namespace GpuStick.Core;

/// <summary>What the GPU reports at one moment.</summary>
public sealed record GpuReading
{
    /// <summary>The name of the card, such as "RTX 3070".</summary>
    public required string Name { get; init; }

    /// <summary>How busy the GPU is, 0 to 100.</summary>
    public required double UsagePercent { get; init; }

    /// <summary>Memory in use, in bytes.</summary>
    public required double MemoryUsed { get; init; }

    /// <summary>Memory on the card, in bytes.</summary>
    public required double MemoryTotal { get; init; }

    /// <summary>The temperature of the GPU.</summary>
    public required double TemperatureCelsius { get; init; }

    /// <summary>The power it draws.</summary>
    public required double PowerWatts { get; init; }

    /// <summary>The fan speed, 0 to 100.</summary>
    public required double FanPercent { get; init; }
}
