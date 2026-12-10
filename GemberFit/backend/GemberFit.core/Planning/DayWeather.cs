namespace GemberFit.core.Planning;

/// <summary>What the forecast says about a day between 08:00 and 20:00 (PLAN.md D55, D58).</summary>
public enum DayWeather
{
    /// <summary>No forecast for the day, or a day that is over.</summary>
    None = 0,

    /// <summary>A dry stretch at least as long as the walk: a sun on Vandaag.</summary>
    Dry = 1,

    /// <summary>No dry stretch long enough: a drop on Vandaag.</summary>
    Wet = 2,
}
