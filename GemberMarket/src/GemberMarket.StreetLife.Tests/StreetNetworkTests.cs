using GemberMarket.Core.Map;

namespace GemberMarket.StreetLife.Tests;

public sealed class StreetNetworkTests
{
    public static TheoryData<string> Maps => new("village", "region", "city");

    [Theory]
    [MemberData(nameof(Maps))]
    public void WaysJoinEndToStart(string map)
    {
        foreach (var way in Towns.Network(map).Ways)
        {
            foreach (var next in way.Next)
            {
                Assert.True(
                    Vector2.Distance(way.Line.PointAt(way.Length), next.Line.PointAt(0)) < 0.14f,
                    $"{Name(map, way)} ends at {way.Line.PointAt(way.Length)}, {Name(map, next)} starts at {next.Line.PointAt(0)}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void LanesFollowTheMapsOneWayStreetsAndLaneCounts(string map)
    {
        var network = Towns.Network(map);
        foreach (var lanes in network.Ways.Where(w => w.Kind == WayKind.Lane).GroupBy(w => w.Segment))
        {
            var record = network.Map.Segment(lanes.Key);
            Assert.Equal(record.LanesPerDirection * (record.OneWay ? 1 : 2), lanes.Count());
            Assert.True(!record.OneWay || lanes.All(l => !l.Reverse), $"{record.Id} is one-way");
        }

        foreach (var lane in network.Ways.Where(w => w.Kind is WayKind.Lane or WayKind.BikeLane))
        {
            var centre = new WayLine(network.Map.CentreLine(lane.Segment).ToArray().Select(p => new Vector2((float)p.X, (float)p.Y)));
            var middle = lane.Line.PointAt(lane.Length / 2);
            var (along, _) = centre.Project(middle);
            var forward = centre.DirectionAt(along) * (lane.Reverse ? -1 : 1);
            Assert.True(Vector2.Dot(forward, lane.Line.DirectionAt(lane.Length / 2)) > 0.8f, $"{Name(map, lane)} runs the wrong way");
            Assert.True(network.Map.Segment(lane.Segment).OneWay || Vector2.Dot(WayLine.Right(forward), middle - centre.PointAt(along)) > 0, $"{Name(map, lane)} isn't on the right");
        }
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void EveryLaneLeadsOnUnlessTheRoadEnds(string map)
    {
        var network = Towns.Network(map);
        foreach (var lane in network.Ways.Where(w => w.Kind is WayKind.Lane or WayKind.BikeLane && w.Next.Count == 0))
        {
            var junction = network.Junctions[lane.Junction];
            var ways = junction.Arms.Count(a => a.Segment != lane.Segment && !(lane.Kind == WayKind.BikeLane && network.Map.Segment(a.Segment).RoadType == RoadType.Motorway) && !(network.Map.Segment(a.Segment).OneWay && !a.AtStart));
            Assert.True(ways == 0, $"{Name(map, lane)} leads nowhere, at a junction with {ways} ways on");
        }
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void TurnsBendSmoothlyAndStayInTheJunction(string map)
    {
        var network = Towns.Network(map);
        var problems = new List<string>();
        foreach (var turn in network.Ways.Where(w => w.Kind is WayKind.Turn or WayKind.BikeTurn))
        {
            var junction = network.Junctions[turn.Junction];
            var reach = junction.Arms.Max(a => Math.Max(a.StopLine, a.LeaveAt)) + 14;
            if (turn.Line.Points.Any(p => Vector2.Distance(p, junction.At) > reach))
            {
                problems.Add($"{Name(map, turn)} leaves its junction");
            }

            var slowest = Enumerable.Range(0, (int)turn.Length + 1).Min(i => turn.SpeedAt(i));
            if (slowest < 1.3f)
            {
                problems.Add($"{Name(map, turn)} at {junction.At} bends too sharply: {slowest * 3.6f:0} km/h over {turn.Length:0.0} m, bend {turn.Bend:0.00}");
            }
        }

        Assert.True(problems.Count == 0, $"{problems.Count}:\n" + string.Join('\n', problems.Take(25)));
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void PavementsKeepOffTheRoad(string map)
    {
        var network = Towns.Network(map);
        var problems = new List<string>();
        foreach (var way in network.Ways.Where(w => w.Kind is WayKind.Pavement or WayKind.Corner && w.Next.Count > 0))
        {
            for (var at = 0f; at < way.Length; at += 0.5f)
            {
                var point = way.Line.PointAt(at);
                foreach (var arm in network.Junctions[way.Junction].Arms)
                {
                    var (_, away) = arm.Line.Project(point);
                    if (away < arm.Shape.OuterHalf - 0.45f)
                    {
                        problems.Add($"{Name(map, way)} at {point} is {arm.Shape.OuterHalf - away:0.0} m onto {network.Map.Segment(arm.Segment).Id}");
                        at = way.Length;
                        break;
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, $"{problems.Count}:\n" + string.Join('\n', problems.Take(25)));
        Assert.Contains(network.Ways, w => w.Kind == WayKind.Crossing);
    }

    [Fact]
    public void AConflictIsKnownToBothTurns()
    {
        foreach (var turn in Towns.Network("region").Ways)
        {
            foreach (var conflict in turn.Conflicts)
            {
                var back = Assert.Single(conflict.Other.Conflicts, c => c.Other == turn);
                Assert.False(back.OtherFirst && conflict.OtherFirst, $"way {turn.Index} and way {conflict.Other.Index} both wait for each other");
            }
        }
    }

    [Fact]
    public void ANetworkIsTheSameEveryTime()
    {
        var map = Towns.Map("village");
        var once = StreetNetwork.Create(map, Enumerable.Range(0, map.SegmentCount), s => Towns.Shape(map, s), (_, _) => true);
        var twice = StreetNetwork.Create(map, Enumerable.Range(0, map.SegmentCount).Reverse(), s => Towns.Shape(map, s), (_, _) => true);
        Assert.Equal(once.Ways.Select(w => (w.Kind, w.Length, w.Next.Count)), twice.Ways.Select(w => (w.Kind, w.Length, w.Next.Count)));
    }

    [Fact]
    public void PeopleWalkRoundWhatStandsOnThePavement()
    {
        var map = Towns.Map("village");
        var free = Towns.Network("village").Ways.First(w => w is { Kind: WayKind.Pavement, Length: > 40 });
        var post = free.Line.PointAt(free.Length / 2);
        var network = StreetNetwork.Create(map, Enumerable.Range(0, map.SegmentCount), s => Towns.Shape(map, s), (p, room) => Vector2.Distance(p, post) > room + 0.15f);
        Assert.All(network.Ways.Where(w => w.Kind == WayKind.Pavement), w => Assert.True(w.Line.Project(post).Away > 0.35f));
    }

    private static string Name(string map, Way way) =>
        $"{way.Kind} {way.Index} ({(way.Segment >= 0 ? Towns.Network(map).Map.Segment(way.Segment).Id : $"junction {way.Junction}, arms {way.Arms}")}{(way.Reverse ? ", back" : "")})";
}
