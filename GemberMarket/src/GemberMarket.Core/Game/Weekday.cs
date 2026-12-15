namespace GemberMarket.Core.Game;

/// <summary>A day of the week; demand differs by weekday (BUILD_BRIEF §6.5).</summary>
public enum Weekday
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Monday.</summary>
    Monday,

    /// <summary>Tuesday.</summary>
    Tuesday,

    /// <summary>Wednesday.</summary>
    Wednesday,

    /// <summary>Thursday.</summary>
    Thursday,

    /// <summary>Friday.</summary>
    Friday,

    /// <summary>Saturday.</summary>
    Saturday,

    /// <summary>Sunday.</summary>
    Sunday,
}
