namespace GemberMarket.Core.Staff;

/// <summary>How a driver weighs expected travel time against its spread when picking roads (BUILD_BRIEF §6.4).</summary>
public enum DriverArchetype
{
    /// <summary>Not set; content must name one.</summary>
    None,
    /// <summary>Avoids uncertainty: weighs the spread heavily and prefers the motorway, even when it is longer.</summary>
    Cautious,
    /// <summary>Looks only at expected travel time and gambles on the shortcut through town.</summary>
    Daredevil,
    /// <summary>Plans on free-flow times, the satnav into rush hour; knows only the motorway and main roads.</summary>
    Rookie,
    /// <summary>Uses the true congestion curves and knows extra roads.</summary>
    Veteran,
}
