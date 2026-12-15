namespace GemberMarket.Core.Content;

/// <summary>content/drivers.json: the named drivers (BUILD_BRIEF §6.8). S1 has what road choice needs; S2 adds hours, fatigue and trust.</summary>
public sealed record DriversFile
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>Every driver.</summary>
    public required IReadOnlyList<DriverEntry> Drivers { get; init; }
}
