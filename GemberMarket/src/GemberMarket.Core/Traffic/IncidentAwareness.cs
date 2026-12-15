namespace GemberMarket.Core.Traffic;

/// <summary>What someone knows of one incident.</summary>
public enum IncidentAwareness
{
    /// <summary>Hasn't heard of it.</summary>
    None,
    /// <summary>Knows it is there, and expects it to stay until told it has cleared (foreseeable ones keep their announced hours).</summary>
    Active,
    /// <summary>Has heard it is over.</summary>
    Cleared,
}
