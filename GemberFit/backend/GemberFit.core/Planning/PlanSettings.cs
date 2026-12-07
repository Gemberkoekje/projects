namespace GemberFit.core.Planning;

/// <summary>
/// The planner's constants (PLAN.md D34–D41, D53–D55). The API reads each one from config under <c>Plan:</c>,
/// so they can be tuned without a build.
/// </summary>
public sealed record PlanSettings
{
    /// <summary>The first session, with no completed one before it (D36).</summary>
    public int FirstMinutes { get; init; } = 10;

    /// <summary>The shortest session, and the floor of a shrunk baseline (D34, D35).</summary>
    public int MinMinutes { get; init; } = 10;

    /// <summary>The longest session (D34).</summary>
    public int MaxMinutes { get; init; } = 45;

    /// <summary>The baseline is the median of this many last completed sessions (D34).</summary>
    public int BaselineSessions { get; init; } = 6;

    /// <summary>From this readiness up: <see cref="MoreFactor"/> (D34).</summary>
    public int MoreFrom { get; init; } = 70;

    /// <summary>The baseline's factor on a good day (brief: 1.15).</summary>
    public double MoreFactor { get; init; } = 1.15;

    /// <summary>From this readiness up: <see cref="NormalFactor"/> (D34).</summary>
    public int NormalFrom { get; init; } = 40;

    /// <summary>The baseline's factor on an ordinary day (brief: 0.9).</summary>
    public double NormalFactor { get; init; } = 0.9;

    /// <summary>From this readiness up: <see cref="LightFactor"/>; below it a rest day (D34).</summary>
    public int LightFrom { get; init; } = 25;

    /// <summary>The baseline's factor on a light day (brief: 0.6).</summary>
    public double LightFactor { get; init; } = 0.6;

    /// <summary>Days without a completed session before the baseline shrinks (D35).</summary>
    public int BreakGraceDays { get; init; } = 3;

    /// <summary>The share of the baseline lost per day after that (D35).</summary>
    public double BreakShrinkPerDay { get; init; } = 0.05;

    /// <summary>A week's minutes stay within this share of the last week with sessions… (D35).</summary>
    public double WeekCapFactor { get; init; } = 1.1;

    /// <summary>…plus this many minutes (D35).</summary>
    public int WeekCapExtraMinutes { get; init; } = 10;

    /// <summary>The warm-up (D38).</summary>
    public int WarmUpSeconds { get; init; } = 120;

    /// <summary>The cool-down (D38).</summary>
    public int CoolDownSeconds { get; init; } = 120;

    /// <summary>Rest after an exercise (D38).</summary>
    public int RestSeconds { get; init; } = 30;

    /// <summary>Rest after a round (D38).</summary>
    public int RoundRestSeconds { get; init; } = 60;

    /// <summary>Added to every set to get ready (D38).</summary>
    public int GetReadySeconds { get; init; } = 10;

    /// <summary>Calves join a session from this many minutes (D38).</summary>
    public int CalvesFromMinutes { get; init; } = 20;

    /// <summary>"Lichter maken" and a rest day's option (D38).</summary>
    public int LighterMinutes { get; init; } = 10;

    /// <summary>The easier version at the bottom of a ladder: this share of the target (D38).</summary>
    public double LighterShare { get; init; } = 0.6;

    /// <summary>An exercise done on this many days in a row is replaced by its easier version the day after (D38).</summary>
    public int RepeatDays { get; init; } = 2;

    /// <summary>After an unwell stop, readiness is at most this (D41).</summary>
    public int UnwellReadiness { get; init; } = 25;

    /// <summary>Yesterday's load is compared with the median of this many days before it (D40).</summary>
    public int LoadDays { get; init; } = 14;

    /// <summary>"Zwaarder belast" from this many times the median (D40).</summary>
    public double HeavierRatio { get; init; } = 1.5;

    /// <summary>"Veel zwaarder belast" from this many times the median (the Vandaag mock).</summary>
    public double MuchHeavierRatio { get; init; } = 2.5;

    /// <summary>"Lichter belast" under this many times the median (D40).</summary>
    public double LighterRatio { get; init; } = 0.5;

    /// <summary>The walk's baseline until there are completed walks (D54).</summary>
    public int WalkFirstMinutes { get; init; } = 20;

    /// <summary>The shortest walk (D54).</summary>
    public int WalkMinMinutes { get; init; } = 10;

    /// <summary>The longest walk (D54).</summary>
    public int WalkMaxMinutes { get; init; } = 60;

    /// <summary>An easy stretch of the walk; the first and the last one are at least this long (D53).</summary>
    public int WalkEasyMinutes { get; init; } = 3;

    /// <summary>A brisk stretch of the walk (D53).</summary>
    public int WalkBriskMinutes { get; init; } = 2;

    /// <summary>A walk of this many minutes or more has brisk stretches (D53).</summary>
    public int WalkBriskFromMinutes { get; init; } = 11;

    /// <summary>"Lichter maken" outdoors: an easy walk (D53).</summary>
    public int LighterWalkMinutes { get; init; } = 10;

    /// <summary>The day's dry window starts at this hour (D55).</summary>
    public int DryFromHour { get; init; } = 8;

    /// <summary>…and ends at this hour (D55).</summary>
    public int DryToHour { get; init; } = 20;

    /// <summary>An hour is dry with less rain than this, in millimetres… (D55).</summary>
    public double DryMaxMillimetres { get; init; } = 0.1;

    /// <summary>…and a rain chance under this, in percent (D55).</summary>
    public int DryMaxChance { get; init; } = 40;

    /// <summary>An older forecast counts as none, so the plan stays indoor (D55).</summary>
    public int ForecastMaxAgeHours { get; init; } = 6;
}
