namespace GemberMarket.Core.Traffic;

/// <summary>One line of a traffic bulletin.</summary>
public enum RadioItemKind
{
    /// <summary>Not set.</summary>
    None,
    /// <summary>News radio: an accident that started since the last bulletin.</summary>
    Started,
    /// <summary>News radio: an accident that ended since the last bulletin.</summary>
    Cleared,
    /// <summary>Advisory: an incident that is on now, of any kind.</summary>
    Active,
    /// <summary>Advisory: a road whose rush-hour congestion is at or above the jam level.</summary>
    Jam,
}
