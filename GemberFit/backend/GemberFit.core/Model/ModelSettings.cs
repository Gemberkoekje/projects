namespace GemberFit.core.Model;

/// <summary>
/// The model's constants (PLAN.md D24–D31). The defaults are the brief's starting values with the
/// plan's changes; the API reads each one from config under <c>Model:</c>, so they can be tuned
/// without a build.
/// </summary>
public sealed record ModelSettings
{
    /// <summary>The time zone that local days are counted in (D28), as an IANA id.</summary>
    public string TimeZone { get; init; } = "Europe/Amsterdam";

    /// <summary>Samples below this are dropped (D24).</summary>
    public int MinBpm { get; init; } = 35;

    /// <summary>Samples above this are dropped (D24).</summary>
    public int MaxBpm { get; init; } = 220;

    /// <summary>A minute further than this from the median around it is a spike (D24).</summary>
    public int SpikeBpm { get; init; } = 35;

    /// <summary>"Around a minute" for the spike filter: this many minutes either side, itself included (D24).</summary>
    public int SpikeWindowMinutes { get; init; } = 5;

    /// <summary>Gaps of up to this many minutes are filled by interpolation; longer ones are no coverage (D24).</summary>
    public int MaxGapMinutes { get; init; } = 15;

    /// <summary>Step-lock needs at least this many steps a minute (D27).</summary>
    public int StepLockMinSteps { get; init; } = 90;

    /// <summary>Step-lock needs heart rate within this many bpm of the steps per minute (D27).</summary>
    public int StepLockBpm { get; init; } = 5;

    /// <summary>Step-lock needs this many minutes in a row (D27).</summary>
    public int StepLockRunMinutes { get; init; } = 3;

    /// <summary>A step-lock minute adds this share of its TRIMP (D27).</summary>
    public double StepLockWeight { get; init; } = 0.5;

    /// <summary>A minute adds TRIMP only from this heart-rate reserve fraction up (D25).</summary>
    public double LoadFloor { get; init; } = 0.3;

    /// <summary>The factor of Banister's TRIMP (brief: 0.64).</summary>
    public double TrimpFactor { get; init; } = 0.64;

    /// <summary>The exponent of Banister's TRIMP (brief: 1.92).</summary>
    public double TrimpExponent { get; init; } = 1.92;

    /// <summary>A day with fewer covered waking hours than this has low coverage (D28).</summary>
    public double LowCoverageHours { get; init; } = 11;

    /// <summary>
    /// The TRIMP per step until there is a fully covered waking hour to fit it on (D28). Only the
    /// first days before any heart rate use it.
    /// </summary>
    public double DefaultStepsFactor { get; init; } = 0.003;

    /// <summary>A day without any data takes the median load of this many days before it (D28).</summary>
    public int EstimateDays { get; init; } = 14;

    /// <summary>The buffer's time constant in days (brief: 42).</summary>
    public double BufferDays { get; init; } = 42;

    /// <summary>Fatigue's time constant in days (brief: 7).</summary>
    public double FatigueDays { get; init; } = 7;

    /// <summary>Buffer and fatigue start at the mean load of this many first days (D29).</summary>
    public int SeedDays { get; init; } = 7;

    /// <summary>The resting heart rate's baseline is the median of this many nights before (D26).</summary>
    public int RestingBaselineDays { get; init; } = 14;

    /// <summary>A night's resting heart rate is its lowest average over this many minutes (D26).</summary>
    public int RestingWindowMinutes { get; init; } = 30;

    /// <summary>The resting heart rate until there is any night with enough heart rate (D26).</summary>
    public double DefaultRestingHeartRate { get; init; } = 60;

    /// <summary>The maximum heart rate when neither an age nor an override is known (D30).</summary>
    public int DefaultMaxHeartRate { get; init; } = 185;

    /// <summary>A measured maximum must be held for this many minutes in a row (D29).</summary>
    public int MaxHeartRateHoldMinutes { get; init; } = 2;

    /// <summary>Readiness when form is zero (brief: 60).</summary>
    public double ReadinessBase { get; init; } = 60;

    /// <summary>How much form relative to the buffer moves readiness (brief: 80).</summary>
    public double ReadinessFormScale { get; init; } = 80;

    /// <summary>Resting heart rate this many bpm over its baseline costs <see cref="RestingPenalty"/> (brief: 5).</summary>
    public double RestingRaisedBpm { get; init; } = 5;

    /// <summary>Readiness lost for a raised resting heart rate (brief: 10).</summary>
    public int RestingPenalty { get; init; } = 10;

    /// <summary>Resting heart rate this many bpm over its baseline costs <see cref="RestingHighPenalty"/> (brief: 8).</summary>
    public double RestingHighBpm { get; init; } = 8;

    /// <summary>Readiness lost for a high resting heart rate (brief: 20).</summary>
    public int RestingHighPenalty { get; init; } = 20;

    /// <summary>A night shorter than this many hours costs <see cref="ShortSleepPenalty"/> (brief: 6).</summary>
    public double ShortSleepHours { get; init; } = 6;

    /// <summary>Readiness lost for a short night (brief: 10).</summary>
    public int ShortSleepPenalty { get; init; } = 10;

    /// <summary>The time zone of <see cref="TimeZone"/>.</summary>
    /// <returns>The zone; throws when the id is unknown, which is a configuration error.</returns>
    public TimeZoneInfo Zone() => TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
}
