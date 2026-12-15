using System.Text.Json.Nodes;
using GemberMarket.Core.Content;

namespace GemberMarket.Core.Tests;

/// <summary>Strict loading and validation of maps (BUILD_BRIEF §5.8, §9.3), by breaking the real region on purpose.</summary>
public sealed class MapLoaderTests
{
    private const string Region = "maps/region.json";

    [Fact]
    public void TheRealRegionHasNoProblems()
    {
        var problems = MapLoader.Check(new DirectoryContentSource(RepoPaths.GameContent), "region");

        Assert.Empty(problems);
    }

    [Fact]
    public void LoadingCompilesEveryNodeAndSegment()
    {
        var source = new DirectoryContentSource(RepoPaths.GameContent);
        var map = MapLoader.Load(source, "region");

        Assert.Equal("region", map.Id);
        Assert.Equal(map.File.Nodes.Count, map.NodeCount);
        Assert.Equal(map.File.Segments.Count, map.SegmentCount);
        Assert.True(map.TryGetSegment("zuidkade-2", out var zuidkade));
        Assert.Equal(138, map.SegmentLength(zuidkade), 6);
    }

    [Fact]
    public void AnUnknownPropertyIsAnError() =>
        AssertProblem(m => Segment(m, 0)["colour"] = "red", "$.segments[0].colour");

    [Fact]
    public void AnEnumMustBeItsExactCamelCaseName()
    {
        AssertProblem(m => Segment(m, 0)["roadType"] = "OldTown", "$.segments[0].roadType");
        AssertProblem(m => Segment(m, 0)["roadType"] = 4, "$.segments[0].roadType");
    }

    [Fact]
    public void AMissingRequiredPropertyIsAnError() =>
        AssertProblem(m => Segment(m, 0).AsObject().Remove("to"), "$");

    [Fact]
    public void ANullIsAnError() =>
        AssertProblem(m => Segment(m, 0)["name"] = null, "$.segments[0].name");

    [Fact]
    public void APointIsExactlyTwoNumbers() =>
        AssertProblem(m => Segment(m, 0)["bends"] = new JsonArray(new JsonArray(1, 2, 3)), "$.segments[0].bends");

    [Fact]
    public void TheIdMatchesTheFileName() =>
        AssertProblem(m => m["id"] = "town", "$.id", "doesn't match the file name");

    [Fact]
    public void IdsAreLowercaseWithHyphens() =>
        AssertProblem(m => Node(m, 0)["id"] = "Singel_Kerk", "$.nodes[0].id", "not a valid id");

    [Fact]
    public void IdsAreUnique() =>
        AssertProblem(m => Segment(m, 1)["id"] = Segment(m, 0)["id"]!.GetValue<string>(), "$.segments[1].id", "used twice");

    [Fact]
    public void SegmentsJoinExistingNodes() =>
        AssertProblem(m => Segment(m, 0)["from"] = "nowhere", "$.segments[0].from", "no node 'nowhere'");

    [Fact]
    public void ASegmentJoinsTwoDifferentNodes() =>
        AssertProblem(m => Segment(m, 0)["to"] = Segment(m, 0)["from"]!.GetValue<string>(), "$.segments[0].to", "same node");

    [Fact]
    public void ARoadTypeIsSet() =>
        AssertProblem(m => Segment(m, 0)["roadType"] = "none", "$.segments[0].roadType", "not set");

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void LanesPerDirectionIsOneToFour(int lanes) =>
        AssertProblem(m => Segment(m, 0)["lanesPerDirection"] = lanes, "$.segments[0].lanesPerDirection");

    [Fact]
    public void ACentreLineNeverRepeatsAPoint()
    {
        // kerkstraat-1 starts at singel-kerk (30, 182).
        AssertProblem(m => Segment(m, 0)["bends"] = new JsonArray(new JsonArray(30, 182)), "$.segments[0].bends", "same place");
    }

    [Fact]
    public void AccessHoursAreWindows() =>
        AssertProblem(m => Segment(m, 0)["access"]!["hours"] = new JsonArray("07:00"), "$.segments[0].access.hours");

    [Fact]
    public void AnAreaHasAKindAndAnOutlineWithArea()
    {
        AssertProblem(m => List(m, "areas")[0]!["kind"] = "none", "$.areas[0].kind", "not set");
        AssertProblem(m => List(m, "areas")[0]!["polygon"] = Points((0, 0), (10, 0)), "$.areas[0].polygon", "three points");
        AssertProblem(m => List(m, "areas")[0]!["polygon"] = Points((0, 0), (10, 0), (20, 0)), "$.areas[0].polygon", "no area");
    }

    [Fact]
    public void ALotFacesAnExistingSegment() =>
        AssertProblem(m => List(m, "lots")[0]!["faces"] = "nowhere", "$.lots[0].faces", "no segment");

    [Fact]
    public void AStoreLotNeedsASite() =>
        AssertProblem(m => Lot(m, "centrum").AsObject().Remove("site"), "$.lots[", "needs a site");

    [Fact]
    public void ASiteStandsOnALotThatNamesIt() =>
        AssertProblem(m => List(m, "sites")[0]!["lot"] = "b2-south", "$.sites[0].lot", "doesn't name this site");

    [Fact]
    public void ASiteStandsOnALotOfItsKind() =>
        AssertProblem(m => List(m, "sites")[0]!["kind"] = "depot", "$.sites[0].lot", "Depot lot");

    [Fact]
    public void VansStopAtAnEndOfTheSegmentTheSiteFaces() =>
        AssertProblem(m => List(m, "sites")[0]!["node"] = "park-ring", "$.sites[0].node", "not an end of segment");

    [Fact]
    public void EveryNodeIsOnASegment() =>
        AssertProblem(m => List(m, "nodes").Add(new JsonObject { ["id"] = "lonely", ["x"] = 0, ["y"] = 0 }), "$.nodes[17]", "not on any segment");

    [Fact]
    public void EveryNodeReachesEveryOtherAlongTheOneWayStreets() =>
        // park-ring hangs off parkweg-5 alone: made one-way, vans could drive to it but never back.
        AssertProblem(m => Segment(m, 23)["oneWay"] = true, "$.nodes[16]", "can't be reached from node 'park-ring'");

    [Fact]
    public void LoadThrowsWithEveryProblem()
    {
        var source = Source(m =>
        {
            Segment(m, 0)["from"] = "nowhere";
            Segment(m, 1)["roadType"] = "none";
        });

        var ex = Assert.Throws<ContentLoadException>(() => MapLoader.Load(source, "region"));

        Assert.Equal(2, ex.Problems.Count);
        Assert.All(ex.Problems, p => Assert.Equal(ProblemSeverity.Error, p.Severity));
    }

    [Fact]
    public void AMissingMapIsAProblem()
    {
        var problems = MapLoader.Check(new InMemoryContentSource(), "region");

        Assert.Equal("file is missing", Assert.Single(problems).Message);
    }

    private static void AssertProblem(Action<JsonNode> edit, string pathStart, string message = "")
    {
        var problems = MapLoader.Check(Source(edit), "region");

        Assert.Contains(
            problems,
            p => p.Severity == ProblemSeverity.Error
                && p.File == Region
                && p.JsonPath.StartsWith(pathStart, StringComparison.Ordinal)
                && p.Message.Contains(message, StringComparison.Ordinal));
    }

    private static InMemoryContentSource Source(Action<JsonNode> edit)
    {
        var source = InMemoryContentSource.FromDirectory(RepoPaths.GameContent);
        source.Edit(Region, edit);
        return source;
    }

    private static JsonArray List(JsonNode map, string name) => map[name]!.AsArray();

    private static JsonNode Node(JsonNode map, int index) => List(map, "nodes")[index]!;

    private static JsonNode Segment(JsonNode map, int index) => List(map, "segments")[index]!;

    private static JsonNode Lot(JsonNode map, string id) =>
        List(map, "lots").First(l => l!["id"]!.GetValue<string>() == id)!;

    private static JsonArray Points(params (double X, double Y)[] points) =>
        new(points.Select(p => (JsonNode)new JsonArray(p.X, p.Y)).ToArray());
}
