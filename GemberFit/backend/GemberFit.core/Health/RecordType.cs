namespace GemberFit.core.Health;

/// <summary>The kinds of Health Connect data GemberFit keeps.</summary>
public enum RecordType
{
    /// <summary>No kind: never stored.</summary>
    None = 0,

    /// <summary>Heart-rate samples (Health Connect's <c>HeartRateRecord</c>).</summary>
    HeartRate = 1,

    /// <summary>One resting heart rate per day (<c>RestingHeartRateRecord</c>).</summary>
    RestingHeartRate = 2,

    /// <summary>Heart-rate variability, RMSSD (<c>HeartRateVariabilityRmssdRecord</c>).</summary>
    HeartRateVariability = 3,

    /// <summary>A night's sleep with its stages (<c>SleepSessionRecord</c>).</summary>
    Sleep = 4,

    /// <summary>A workout logged on the band (<c>ExerciseSessionRecord</c>).</summary>
    Exercise = 5,

    /// <summary>Steps per minute, summed per hour (<see cref="StepsHour"/>).</summary>
    Steps = 6,
}
