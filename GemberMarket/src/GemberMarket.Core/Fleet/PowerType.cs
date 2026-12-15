namespace GemberMarket.Core.Fleet;

/// <summary>What drives a vehicle (BUILD_BRIEF §6.7).</summary>
public enum PowerType
{
    /// <summary>Not set; content must name one.</summary>
    None,
    /// <summary>Zero-emission and quiet; range-limited (S2).</summary>
    Electric,
    /// <summary>Not zero-emission, so kept out of the restricted centre.</summary>
    Diesel,
}
