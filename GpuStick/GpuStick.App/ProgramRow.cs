namespace GpuStick.App;

/// <summary>A row of the program list, ready to display.</summary>
internal sealed record ProgramRow
{
    /// <summary>The name of the program.</summary>
    public required string Name { get; init; }

    /// <summary>Its usage, such as "49%".</summary>
    public required string Usage { get; init; }

    /// <summary>Its memory, such as "2.3 GB".</summary>
    public required string Memory { get; init; }
}
