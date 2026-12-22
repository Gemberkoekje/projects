using GemberMarket.Core.Fleet;
using GemberMarket.Core.Map;
using GemberMarket.Core.Stores;

namespace GemberMarket.Core.Content;

/// <summary>Everything the day simulation reads (BUILD_BRIEF §7.1), loaded and checked by <see cref="GameContentLoader"/>.</summary>
public sealed record GameContent
{
    /// <summary>The region's road map.</summary>
    public required RoadMap Map { get; init; }

    /// <summary>What is planned round the map; only for showing, the day doesn't use it.</summary>
    public required RegionPlanFile RegionPlan { get; init; }

    /// <summary>Road types, the balance, drivers, vehicle types, driver notes and the radio.</summary>
    public required TrafficContent Traffic { get; init; }

    /// <summary>Product lines.</summary>
    public required LinesFile Lines { get; init; }

    /// <summary>Stores.</summary>
    public required StoresFile Stores { get; init; }

    /// <summary>Franchise owners.</summary>
    public required OwnersFile Owners { get; init; }

    /// <summary>Scenarios, by file order.</summary>
    public required IReadOnlyList<ScenarioFile> Scenarios { get; init; }

    /// <summary>Cause texts.</summary>
    public required TemplatesFile CauseTexts { get; init; }

    /// <summary>Failure and feed texts.</summary>
    public required TemplatesFile EventTexts { get; init; }

    /// <summary>Rejection texts.</summary>
    public required TemplatesFile RejectionTexts { get; init; }

    /// <summary>The planning screen's texts.</summary>
    public required TemplatesFile UiTexts { get; init; }

    /// <summary>The balance.</summary>
    public BalanceFile Balance => Traffic.Balance;

    /// <summary>A line by id.</summary>
    public LineEntry Line(string id) =>
        Lines.Lines.FirstOrDefault(l => l.Id == id) ?? throw new KeyNotFoundException($"lines.json has no line '{id}'.");

    /// <summary>A store by id.</summary>
    public StoreEntry Store(string id) =>
        Stores.Stores.FirstOrDefault(s => s.Id == id) ?? throw new KeyNotFoundException($"stores.json has no store '{id}'.");

    /// <summary>An owner by id.</summary>
    public OwnerEntry Owner(string id) =>
        Owners.Owners.FirstOrDefault(o => o.Id == id) ?? throw new KeyNotFoundException($"owners.json has no owner '{id}'.");

    /// <summary>A scenario by id.</summary>
    public ScenarioFile Scenario(string id) =>
        Scenarios.FirstOrDefault(s => s.Id == id) ?? throw new KeyNotFoundException($"There is no scenario '{id}'.");

    /// <summary>The numbers behind a personality.</summary>
    public PersonalityBalance Personality(OwnerPersonality personality) =>
        Balance.Orders.Personalities.FirstOrDefault(p => p.Personality == personality)
        ?? throw new KeyNotFoundException($"balance.json has no orders entry for {personality}.");

    /// <summary>The cost per kilometre of a power type.</summary>
    public decimal CostPerKm(PowerType power) =>
        Balance.Money.PerKm.FirstOrDefault(p => p.Power == power)?.Cost
        ?? throw new KeyNotFoundException($"balance.json has no cost per km for {power}.");
}
