namespace GemberMarket.Core.Staff;

/// <summary>The station a driver listens to (BUILD_BRIEF §6.4): it decides when they hear about incidents.</summary>
public enum RadioStation
{
    /// <summary>Not set; content must name one.</summary>
    None,
    /// <summary>The news radio: traffic news every 15 minutes plus the hourly advisory.</summary>
    News,
    /// <summary>A music station: only the hourly traffic advisory.</summary>
    Music,
}
