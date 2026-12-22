using System.Text.Json.Nodes;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Tests;

/// <summary>The region round the map: the real file, and the checks that keep it apart from the map in play.</summary>
public sealed class RegionPlanTests
{
    private static readonly RegionPlanFile Plan = TestGame.Content.RegionPlan;

    [Fact]
    public void TheRegionHasWhatTheDesignerAskedFor()
    {
        Assert.True(Plan.Placeholder);
        Assert.Equal(3, Plan.Places.Count(p => p.Kind == PlannedPlaceKind.City));
        Assert.Equal(6, Plan.Places.Count(p => p.Kind == PlannedPlaceKind.Town));
        Assert.Equal(15, Plan.Places.Count(p => p.Kind == PlannedPlaceKind.Village));
        Assert.Contains(Plan.Sites, s => s.Kind == PlannedSiteKind.Airport);
        Assert.Contains(Plan.Sites, s => s.Kind == PlannedSiteKind.Mall);
        Assert.Equal(["A", "B", "C", "D", "E", "F"], Plan.Plots.Select(p => p.Name));
        Assert.Equal(7, Plan.Roads.Count(r => r.Narrow));
        Assert.All(Plan.Roads.Where(r => r.Narrow), r => Assert.Equal(RoadType.Motorway, r.RoadType));
    }

    [Fact]
    public void TheMapInPlayIsFlatAndTheHillsAndThePolderAreNot()
    {
        var heights = new HeightGrid(Plan.Heights.Origin, Plan.Heights.Step, Plan.Heights.Rows);

        Assert.All(TestGame.Content.Map.File.Nodes, n => Assert.Equal(1, heights.HeightAt(new MapPoint(n.X, n.Y)), 0));
        Assert.True(heights.HeightAt(new MapPoint(10_000, -11_000)) > 60);
        Assert.InRange(heights.HeightAt(new MapPoint(-14_000, -10_000)), -5, -2);
        Assert.True(heights.HeightAt(new MapPoint(-33_000, -10_000)) < -15);
    }

    [Fact]
    public void TheRoutesDontUseThePlannedRoads()
    {
        var map = TestGame.Content.Map;

        Assert.All(Plan.Roads, r => Assert.DoesNotContain(map.File.Segments, s => s.Id == r.Id));
        Assert.All(Plan.Nodes, n => Assert.False(map.TryGetNode(n.Id, out _)));
    }

    [Fact]
    public void ARoadEndsAtAKnownNode() =>
        AssertProblem(j => j["roads"]![0]!["to"] = "nowhere", "$.roads[0].to", "no node 'nowhere'");

    [Fact]
    public void ANodeDoesntTakeTheIdOfOneOnTheMap() =>
        AssertProblem(j => j["nodes"]![0]!["id"] = "depot", "$.nodes[0].id", "'depot' is used twice");

    [Fact]
    public void EveryNodeCanBeReachedFromTheMap() =>
        AssertProblem(j => j["ferries"]!.AsArray().Clear(), "$.nodes[", "'schelpoog' can't be reached");

    [Fact]
    public void NothingIsPlannedOnTheMapInPlay() =>
        AssertProblem(j => j["plots"]![0]!["polygon"] = JsonNode.Parse("[[0, 0], [100, 0], [100, 100]]"), "$.plots[0].polygon", "in play");

    [Fact]
    public void TheMapLiesInsideTheRegion() =>
        AssertProblem(j => j["min"] = JsonNode.Parse("[0, -25000]"), "$.min", "partly outside the region");

    [Fact]
    public void EveryRowOfHeightsIsAsLong() =>
        AssertProblem(j => j["heights"]!["rows"]![3]!.AsArray().RemoveAt(0), "$.heights.rows[3]", "the first has");

    private static void AssertProblem(Action<JsonNode> edit, string pathPrefix, string message)
    {
        var source = InMemoryContentSource.FromDirectory(RepoPaths.GameContent);
        source.Edit(RegionPlanLoader.Path, edit);
        var problems = GameContentLoader.Check(source);

        Assert.Contains(problems, p => p.File == RegionPlanLoader.Path
            && p.JsonPath.StartsWith(pathPrefix, StringComparison.Ordinal) && p.Message.Contains(message, StringComparison.Ordinal));
        Assert.Throws<ContentLoadException>(() => GameContentLoader.Load(source));
    }
}
