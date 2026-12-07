namespace GemberFit.core.Model;

/// <summary>Everything the model reads: all stored heart rate, sleep and steps, deleted records left out.</summary>
public sealed record HealthHistory
{
    /// <summary>History without any data.</summary>
    public static readonly HealthHistory Empty = new HealthHistory();

    /// <summary>Every heart-rate record, of every app.</summary>
    public IReadOnlyList<HeartRate> HeartRates { get; init; } = [];

    /// <summary>Every sleep session, of every app.</summary>
    public IReadOnlyList<SleepSession> SleepSessions { get; init; } = [];

    /// <summary>Every hour of steps.</summary>
    public IReadOnlyList<StepsHour> StepHours { get; init; } = [];
}
