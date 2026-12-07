namespace GemberFit.core.Training;

/// <summary>A press of the stop button (the brief's <c>stop_event</c>, PLAN.md D43).</summary>
public sealed record SessionStop
{
    /// <summary>No stop.</summary>
    public static readonly SessionStop None = new SessionStop();

    /// <summary>The reason chosen on the stop screen.</summary>
    public StopReason Reason { get; init; }

    /// <summary>Seconds into the session.</summary>
    public int AtSecond { get; init; }

    /// <summary>The exercise on screen; empty during warm-up, rest or cool-down.</summary>
    public string ExerciseId { get; init; } = string.Empty;
}
