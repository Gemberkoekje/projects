namespace GemberMarket.Core.Routing;

/// <summary>Something that happened on a drive, for the log, the label and the feed.</summary>
public enum DriveEventKind
{
    /// <summary>Not set.</summary>
    None,
    /// <summary>Left, with the route the driver chose and its note.</summary>
    Departed,
    /// <summary>Heard a traffic bulletin with news for them.</summary>
    HeardBulletin,
    /// <summary>Drove into a queue they hadn't heard of, and radioed it in.</summary>
    SawQueue,
    /// <summary>Chose other roads at a junction, with the reason and a note.</summary>
    Rerouted,
    /// <summary>Reached the destination.</summary>
    Arrived,
    /// <summary>No legal route is left from here.</summary>
    Stuck,
}
