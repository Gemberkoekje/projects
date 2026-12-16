using GemberMarket.Core.Map;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>The street generator's rules, kit/streets.json: widths, colours and furniture.</summary>
internal sealed record StreetRules
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>One entry per road type.</summary>
    public required IReadOnlyDictionary<RoadType, RoadRules> Roads { get; init; }

    /// <summary>Bike lanes.</summary>
    public required BikeLaneRules BikeLane { get; init; }

    /// <summary>Centre lines and lane edges.</summary>
    public required MarkingRules Marking { get; init; }

    /// <summary>Kerbstones.</summary>
    public required KerbRules Kerb { get; init; }

    /// <summary>Pavement colour.</summary>
    public required string Pavement { get; init; }

    /// <summary>What pavements are made of (W3b).</summary>
    public Finish PavementFinish { get; init; } = Finish.Plaster;

    /// <summary>What paved squares are made of (W3b).</summary>
    public Finish SquareFinish { get; init; } = Finish.Plaster;

    /// <summary>The ground where no area says otherwise.</summary>
    public required string Meadow { get; init; }

    /// <summary>Ground colour per area kind; water is drawn as water.</summary>
    public required IReadOnlyDictionary<AreaKind, string> Areas { get; init; }

    /// <summary>Canals and the moat.</summary>
    public required WaterRules Water { get; init; }

    /// <summary>Bridges, found where streets cross water.</summary>
    public required BridgeRules Bridge { get; init; }

    /// <summary>Town gates, found where streets cross the built area's outline.</summary>
    public required GateRules Gate { get; init; }

    /// <summary>Trees, lamps and bollards.</summary>
    public required FurnitureRules Furniture { get; init; }
}
