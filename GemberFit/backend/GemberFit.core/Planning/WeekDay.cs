namespace GemberFit.core.Planning;

/// <summary>One day in the week on Vandaag (PLAN.md D58).</summary>
public sealed record WeekDay
{
    /// <summary>The local day.</summary>
    public DateOnly Date { get; init; }

    /// <summary>
    /// A day with a session: what was played. Otherwise, from today on, what the week's layout expects
    /// (D56), and before today nothing.
    /// </summary>
    public WeekDayKind Kind { get; init; }

    /// <summary>True when a session was logged that day: a tick.</summary>
    public bool Done { get; init; }

    /// <summary>From today on, the forecast's sun or drop; none before today or without a forecast.</summary>
    public DayWeather Weather { get; init; }
}
