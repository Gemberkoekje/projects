namespace GemberMarket.Core.Routing;

/// <summary>Where a drive stands.</summary>
public enum DriveStatus
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>On the road: the next step drives another segment or arrives.</summary>
    Driving,

    /// <summary>Reached the destination.</summary>
    Arrived,

    /// <summary>No legal route is left from where the driver is.</summary>
    Stuck,
}
