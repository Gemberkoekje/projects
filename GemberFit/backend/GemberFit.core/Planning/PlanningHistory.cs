using GemberFit.core.Model;
using GemberFit.core.Training;
using GemberFit.core.Weather;

namespace GemberFit.core.Planning;

/// <summary>Everything a plan is made from (PLAN.md D45: the plan is a function of the stored data).</summary>
public sealed record PlanningHistory
{
    /// <summary>The local day to plan.</summary>
    public DateOnly Today { get; init; }

    /// <summary>
    /// When the plan is made: a dry stretch that is over by then doesn't count (D55). Unset, it is the
    /// start of <see cref="Today"/>.
    /// </summary>
    public DateTimeOffset Now { get; init; }

    /// <summary>The model's rows: at least today, yesterday and the days the load is compared with.</summary>
    public IReadOnlyList<DailyMetrics> Metrics { get; init; } = [];

    /// <summary>Every session log.</summary>
    public IReadOnlyList<SessionLog> Sessions { get; init; } = [];

    /// <summary>Every "Ik voel me weer goed".</summary>
    public IReadOnlyList<FeelFine> FeelFines { get; init; } = [];

    /// <summary>The equipment switched on in Instellingen (D46).</summary>
    public Gear Gear { get; init; } = Gear.Nothing;

    /// <summary>The strength sessions a week set in Instellingen, a minimum (D56).</summary>
    public int StrengthPerWeek { get; init; } = Profile.DefaultStrengthPerWeek;

    /// <summary>The latest forecast; <see cref="Forecast.None"/> without coordinates (D55).</summary>
    public Forecast Forecast { get; init; } = Forecast.None;
}
