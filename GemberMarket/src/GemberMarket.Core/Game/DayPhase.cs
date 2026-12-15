namespace GemberMarket.Core.Game;

/// <summary>Where the day stands (BUILD_BRIEF §6.1).</summary>
public enum DayPhase
{
    /// <summary>Not started.</summary>
    None = 0,

    /// <summary>The clock is stopped at the plan time; the player builds trips and orders stock.</summary>
    Plan,

    /// <summary>The clock runs: vans load, drive, unload and return; stores sell.</summary>
    Running,

    /// <summary>The day has ended and its review is open.</summary>
    Review,

    /// <summary>The scenario's last review was closed.</summary>
    Ended,
}
