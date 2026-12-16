using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>A road's cross-section, from its lanes, one-way flag and bike lanes (BUILD_BRIEF §5.8) and the street rules.</summary>
/// <param name="CarriageHalf">Centre line to the carriageway's edge.</param>
/// <param name="OuterHalf">Centre line to the outer edge of the bike lane, or of the carriageway when there is none.</param>
/// <param name="PavementHalf">Centre line to the pavement's outer edge; no pavement when not beyond <paramref name="OuterHalf"/>.</param>
/// <param name="Priority">Which surface lies on top where roads meet: busier roads win.</param>
/// <param name="Surface">The carriageway's colour, carrying its finish.</param>
/// <param name="CentreLine">Whether it gets a dashed centre line.</param>
internal readonly record struct RoadProfile(float CarriageHalf, float OuterHalf, float PavementHalf, int Priority, Color Surface, bool CentreLine)
{
    /// <summary>The profile of a segment.</summary>
    public static RoadProfile Of(MapSegment segment, StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(rules);
        var road = rules.Roads[segment.RoadType];
        var directions = segment.OneWay ? 1 : 2;
        var carriageHalf = (float)(segment.LanesPerDirection * directions * road.LaneWidth / 2);
        var outerHalf = carriageHalf + (segment.BikeLane ? (float)rules.BikeLane.Width : 0);
        var priority = segment.RoadType switch
        {
            RoadType.Motorway => 3,
            RoadType.MainRoad => 2,
            RoadType.CityStreet => 1,
            _ => 0,
        };
        return new RoadProfile(carriageHalf, outerHalf, (float)road.HalfWidth, priority, FinishTag.With(Palette.Parse(road.Surface), road.Finish), road.CentreLine && !segment.OneWay);
    }
}
