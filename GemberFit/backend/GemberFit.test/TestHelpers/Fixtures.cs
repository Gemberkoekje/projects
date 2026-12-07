namespace GemberFit.test.TestHelpers;

/// <summary>Records, hours and times the specs share.</summary>
internal static class Fixtures
{
    /// <summary>The device token the API specs configure.</summary>
    public const string Token = "spec-token-0123456789-abcdefghijklmnop";

    /// <summary>The Saturday morning of the brief's step-lock walk, in winter time.</summary>
    public static readonly DateTimeOffset Morning = new DateTimeOffset(2026, 12, 05, 09, 00, 00, TimeSpan.FromHours(1));

    public static readonly DateTime Now = new DateTime(2026, 12, 06, 10, 42, 00, DateTimeKind.Utc);

    public static HeartRate HeartRate(string id = "hr-1", params int[] bpm) => new HeartRate
    {
        Id = id,
        Origin = "com.mi.health",
        Start = Morning,
        End = Morning.AddMinutes(Math.Max(bpm.Length, 1)),
        Samples = (bpm.Length == 0 ? [72, 75, 131] : bpm)
            .Select((value, minute) => new HeartRateSample { Time = Morning.AddMinutes(minute), Bpm = value })
            .ToArray(),
    };

    public static SleepSession Sleep(string id = "sleep-1") => new SleepSession
    {
        Id = id,
        Origin = "com.mi.health",
        Start = Morning.AddHours(-9),
        End = Morning.AddHours(-1),
        Stages = [new SleepStage { Start = Morning.AddHours(-9), End = Morning.AddHours(-5), Stage = 5 }],
    };

    public static RestingHeartRate Resting(string id = "rest-1") => new RestingHeartRate
    {
        Id = id,
        Origin = "com.mi.health",
        Start = Morning,
        End = Morning,
        Bpm = 66,
    };

    public static StepsHourUpload Hour(DateTimeOffset start, int stepsPerMinute = 90) => new StepsHourUpload
    {
        Start = start,
        Minutes = Enumerable.Repeat(stepsPerMinute, StepsHour.MinutesPerHour).ToArray(),
    };

    public static IngestBatchHandler Handler(IHealthDataStore store) => Handler(store, new CountingTrigger());

    public static IngestBatchHandler Handler(IHealthDataStore store, IModelTrigger trigger) => new IngestBatchHandler(store, trigger, NullLogger<IngestBatchHandler>.Instance);
}
