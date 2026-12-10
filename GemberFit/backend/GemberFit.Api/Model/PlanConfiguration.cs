using Microsoft.Extensions.Configuration;

namespace GemberFit.Api.Model;

/// <summary>Reads the planner's constants from config under <c>Plan:</c> (PLAN.md D34–D41, D53–D55); a missing key keeps its default.</summary>
public static class PlanConfiguration
{
    /// <summary>The planner's constants.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The settings.</returns>
    public static PlanSettings Settings(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var d = new PlanSettings();
        return new PlanSettings
        {
            FirstMinutes = configuration.GetValue("Plan:FirstMinutes", d.FirstMinutes),
            MinMinutes = configuration.GetValue("Plan:MinMinutes", d.MinMinutes),
            MaxMinutes = configuration.GetValue("Plan:MaxMinutes", d.MaxMinutes),
            BaselineSessions = configuration.GetValue("Plan:BaselineSessions", d.BaselineSessions),
            MoreFrom = configuration.GetValue("Plan:MoreFrom", d.MoreFrom),
            MoreFactor = configuration.GetValue("Plan:MoreFactor", d.MoreFactor),
            NormalFrom = configuration.GetValue("Plan:NormalFrom", d.NormalFrom),
            NormalFactor = configuration.GetValue("Plan:NormalFactor", d.NormalFactor),
            LightFrom = configuration.GetValue("Plan:LightFrom", d.LightFrom),
            LightFactor = configuration.GetValue("Plan:LightFactor", d.LightFactor),
            BreakGraceDays = configuration.GetValue("Plan:BreakGraceDays", d.BreakGraceDays),
            BreakShrinkPerDay = configuration.GetValue("Plan:BreakShrinkPerDay", d.BreakShrinkPerDay),
            WeekCapFactor = configuration.GetValue("Plan:WeekCapFactor", d.WeekCapFactor),
            WeekCapExtraMinutes = configuration.GetValue("Plan:WeekCapExtraMinutes", d.WeekCapExtraMinutes),
            WarmUpSeconds = configuration.GetValue("Plan:WarmUpSeconds", d.WarmUpSeconds),
            CoolDownSeconds = configuration.GetValue("Plan:CoolDownSeconds", d.CoolDownSeconds),
            RestSeconds = configuration.GetValue("Plan:RestSeconds", d.RestSeconds),
            RoundRestSeconds = configuration.GetValue("Plan:RoundRestSeconds", d.RoundRestSeconds),
            GetReadySeconds = configuration.GetValue("Plan:GetReadySeconds", d.GetReadySeconds),
            CalvesFromMinutes = configuration.GetValue("Plan:CalvesFromMinutes", d.CalvesFromMinutes),
            LighterMinutes = configuration.GetValue("Plan:LighterMinutes", d.LighterMinutes),
            LighterShare = configuration.GetValue("Plan:LighterShare", d.LighterShare),
            RepeatDays = configuration.GetValue("Plan:RepeatDays", d.RepeatDays),
            UnwellReadiness = configuration.GetValue("Plan:UnwellReadiness", d.UnwellReadiness),
            LoadDays = configuration.GetValue("Plan:LoadDays", d.LoadDays),
            HeavierRatio = configuration.GetValue("Plan:HeavierRatio", d.HeavierRatio),
            MuchHeavierRatio = configuration.GetValue("Plan:MuchHeavierRatio", d.MuchHeavierRatio),
            LighterRatio = configuration.GetValue("Plan:LighterRatio", d.LighterRatio),
            WalkFirstMinutes = configuration.GetValue("Plan:WalkFirstMinutes", d.WalkFirstMinutes),
            WalkMinMinutes = configuration.GetValue("Plan:WalkMinMinutes", d.WalkMinMinutes),
            WalkMaxMinutes = configuration.GetValue("Plan:WalkMaxMinutes", d.WalkMaxMinutes),
            WalkEasyMinutes = configuration.GetValue("Plan:WalkEasyMinutes", d.WalkEasyMinutes),
            WalkBriskMinutes = configuration.GetValue("Plan:WalkBriskMinutes", d.WalkBriskMinutes),
            WalkBriskFromMinutes = configuration.GetValue("Plan:WalkBriskFromMinutes", d.WalkBriskFromMinutes),
            LighterWalkMinutes = configuration.GetValue("Plan:LighterWalkMinutes", d.LighterWalkMinutes),
            DryFromHour = configuration.GetValue("Plan:DryFromHour", d.DryFromHour),
            DryToHour = configuration.GetValue("Plan:DryToHour", d.DryToHour),
            DryMaxMillimetres = configuration.GetValue("Plan:DryMaxMillimetres", d.DryMaxMillimetres),
            DryMaxChance = configuration.GetValue("Plan:DryMaxChance", d.DryMaxChance),
            ForecastMaxAgeHours = configuration.GetValue("Plan:ForecastMaxAgeHours", d.ForecastMaxAgeHours),
        };
    }
}
