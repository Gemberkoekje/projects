namespace GemberFit.core.Weather;

/// <summary>One hour of the forecast, from <see cref="Start"/> to an hour later.</summary>
public sealed record ForecastHour
{
    /// <summary>When the hour starts.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>The rain expected in the hour, in millimetres.</summary>
    public double RainMillimetres { get; init; }

    /// <summary>The chance of rain in the hour, in percent.</summary>
    public int RainChance { get; init; }

    /// <summary>The temperature at the start of the hour, in °C.</summary>
    public double Temperature { get; init; }
}
