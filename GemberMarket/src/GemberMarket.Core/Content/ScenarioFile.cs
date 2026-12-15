using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary><c>scenarios/&lt;id&gt;.json</c>: one hand-made scenario (BUILD_BRIEF §7.3).</summary>
public sealed record ScenarioFile
{
    /// <summary>True while the content is a placeholder written by Claude Code.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The scenario's id, the same as its file name.</summary>
    public required string Id { get; init; }

    /// <summary>Its name.</summary>
    public required string Name { get; init; }

    /// <summary>The map it is played on.</summary>
    public required string Map { get; init; }

    /// <summary>How many days it lasts.</summary>
    public required int Days { get; init; }

    /// <summary>The weekday of day 1.</summary>
    public required Weekday StartsOn { get; init; }

    /// <summary>The starting balance, in euros.</summary>
    public required decimal Balance { get; init; }

    /// <summary>The lines in play.</summary>
    public required IReadOnlyList<string> Lines { get; init; }

    /// <summary>The stores in play.</summary>
    public required IReadOnlyList<string> Stores { get; init; }

    /// <summary>The fleet.</summary>
    public required IReadOnlyList<FleetEntry> Fleet { get; init; }

    /// <summary>The drivers' ids.</summary>
    public required IReadOnlyList<string> Drivers { get; init; }

    /// <summary>Depot stock at the start.</summary>
    public required IReadOnlyList<LineCases> DepotStock { get; init; }

    /// <summary>Each store starts with this many days of its forecast per line.</summary>
    public required double StoreStockDays { get; init; }

    /// <summary>Scripted incidents.</summary>
    public IReadOnlyList<ScenarioIncident> Incidents { get; init; } = [];

    /// <summary>Scripted demand events.</summary>
    public IReadOnlyList<DemandEventEntry> DemandEvents { get; init; } = [];
}
