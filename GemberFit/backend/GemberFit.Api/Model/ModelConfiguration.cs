using Microsoft.Extensions.Configuration;

namespace GemberFit.Api.Model;

/// <summary>Reads the model's constants from config under <c>Model:</c> (PLAN.md D31); a missing key keeps its default.</summary>
public static class ModelConfiguration
{
    /// <summary>The model's constants.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The settings, checked for a known time zone.</returns>
    public static ModelSettings Settings(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var d = new ModelSettings();
        var settings = new ModelSettings
        {
            TimeZone = Text(configuration, "Model:TimeZone", d.TimeZone),
            MinBpm = configuration.GetValue("Model:MinBpm", d.MinBpm),
            MaxBpm = configuration.GetValue("Model:MaxBpm", d.MaxBpm),
            SpikeBpm = configuration.GetValue("Model:SpikeBpm", d.SpikeBpm),
            SpikeWindowMinutes = configuration.GetValue("Model:SpikeWindowMinutes", d.SpikeWindowMinutes),
            MaxGapMinutes = configuration.GetValue("Model:MaxGapMinutes", d.MaxGapMinutes),
            StepLockMinSteps = configuration.GetValue("Model:StepLockMinSteps", d.StepLockMinSteps),
            StepLockBpm = configuration.GetValue("Model:StepLockBpm", d.StepLockBpm),
            StepLockRunMinutes = configuration.GetValue("Model:StepLockRunMinutes", d.StepLockRunMinutes),
            StepLockWeight = configuration.GetValue("Model:StepLockWeight", d.StepLockWeight),
            LoadFloor = configuration.GetValue("Model:LoadFloor", d.LoadFloor),
            TrimpFactor = configuration.GetValue("Model:TrimpFactor", d.TrimpFactor),
            TrimpExponent = configuration.GetValue("Model:TrimpExponent", d.TrimpExponent),
            LowCoverageHours = configuration.GetValue("Model:LowCoverageHours", d.LowCoverageHours),
            DefaultStepsFactor = configuration.GetValue("Model:DefaultStepsFactor", d.DefaultStepsFactor),
            EstimateDays = configuration.GetValue("Model:EstimateDays", d.EstimateDays),
            BufferDays = configuration.GetValue("Model:BufferDays", d.BufferDays),
            FatigueDays = configuration.GetValue("Model:FatigueDays", d.FatigueDays),
            SeedDays = configuration.GetValue("Model:SeedDays", d.SeedDays),
            RestingBaselineDays = configuration.GetValue("Model:RestingBaselineDays", d.RestingBaselineDays),
            RestingWindowMinutes = configuration.GetValue("Model:RestingWindowMinutes", d.RestingWindowMinutes),
            DefaultRestingHeartRate = configuration.GetValue("Model:DefaultRestingHeartRate", d.DefaultRestingHeartRate),
            DefaultMaxHeartRate = configuration.GetValue("Model:DefaultMaxHeartRate", d.DefaultMaxHeartRate),
            MaxHeartRateHoldMinutes = configuration.GetValue("Model:MaxHeartRateHoldMinutes", d.MaxHeartRateHoldMinutes),
            ReadinessBase = configuration.GetValue("Model:ReadinessBase", d.ReadinessBase),
            ReadinessFormScale = configuration.GetValue("Model:ReadinessFormScale", d.ReadinessFormScale),
            RestingRaisedBpm = configuration.GetValue("Model:RestingRaisedBpm", d.RestingRaisedBpm),
            RestingPenalty = configuration.GetValue("Model:RestingPenalty", d.RestingPenalty),
            RestingHighBpm = configuration.GetValue("Model:RestingHighBpm", d.RestingHighBpm),
            RestingHighPenalty = configuration.GetValue("Model:RestingHighPenalty", d.RestingHighPenalty),
            ShortSleepHours = configuration.GetValue("Model:ShortSleepHours", d.ShortSleepHours),
            ShortSleepPenalty = configuration.GetValue("Model:ShortSleepPenalty", d.ShortSleepPenalty),
        };

        // An unknown zone is a configuration error: fail at start, naming the key.
        try
        {
            _ = settings.Zone();
        }
        catch (TimeZoneNotFoundException ex)
        {
            throw new InvalidOperationException($"Model:TimeZone '{settings.TimeZone}' is not a known time zone.", ex);
        }

        return settings;
    }

    /// <summary>When the model runs (D31).</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The schedule.</returns>
    public static ModelSchedule Schedule(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new ModelSchedule { Delay = TimeSpan.FromSeconds(configuration.GetValue("Model:RecomputeDelaySeconds", 30.0)) };
    }

    private static string Text(IConfiguration configuration, string key, string fallback)
        => string.IsNullOrWhiteSpace(configuration[key]) ? fallback : configuration[key];
}
