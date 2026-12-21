using System.Text.Json.Nodes;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Tests;

/// <summary>Loading and validation of the traffic content (BUILD_BRIEF §9.3), by breaking the real files on purpose.</summary>
public sealed class TrafficContentTests
{
    private static readonly Lazy<RoadMap> Region = new(() => MapLoader.Load(new DirectoryContentSource(RepoPaths.GameContent), "region"));

    [Fact]
    public void TheRealTrafficContentHasNoProblems() =>
        Assert.Empty(TrafficContentLoader.Check(new DirectoryContentSource(RepoPaths.GameContent), Region.Value));

    [Fact]
    public void TheRealTrafficContentIsMarkedPlaceholder()
    {
        var content = TrafficContentLoader.Load(new DirectoryContentSource(RepoPaths.GameContent), Region.Value);

        Assert.True(content.RoadTypes.Placeholder);
        Assert.True(content.Balance.Placeholder);
        Assert.True(content.Drivers.Placeholder);
        Assert.True(content.VehicleTypes.Placeholder);
        Assert.True(content.DriverNotes.Placeholder);
        Assert.True(content.Radio.Placeholder);
    }

    [Fact]
    public void EveryRoadTypeNeedsAnEntry() =>
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => Array(j, "roadTypes").RemoveAt(3), "$.roadTypes", "no entry for OldTown");

    [Fact]
    public void ACurveCoversTheWholeDay()
    {
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => Curve(j, 0)[0]!["at"] = "01:00", "$.curves[0].points[0].at", "starts at 00:00");
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => Curve(j, 0)[^1]!["at"] = "23:00", "$.curves[0].points[", "ends at 24:00");
    }

    [Fact]
    public void ACurvesTimesGoUp() =>
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => Curve(j, 1)[2]!["at"] = "06:00", "$.curves[1].points[2].at", "times go up");

    [Fact]
    public void ARushHourFactorIsAtLeastOne() =>
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => Curve(j, 1)[2]!["factor"] = 0.9, "$.curves[1].points[2].factor", "1 to");

    [Fact]
    public void ARoadTypesCurveMustExist() =>
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => Array(j, "roadTypes")[0]!["curve"] = "nope", "$.roadTypes[0].curve", "no curve 'nope'");

    [Fact]
    public void ASegmentsCurveOverrideMustExist() =>
        AssertProblem("maps/region.json", j => Array(j, "segments")[0]!["curve"] = "nope", "$.segments[0].curve", "no curve 'nope'");

    [Fact]
    public void TheVariationKeepsEveryTripPositive() =>
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => Array(j, "roadTypes")[3]!["spread"] = 2.5, "$.roadTypes[3].spread", "fastest trip");

    [Fact]
    public void TheVariationQuantilesRunFromZeroToOne() =>
        AssertProblem(TrafficContentLoader.RoadTypesPath, j => j["variation"]!["quantiles"]![0]!["p"] = 0.1, "$.variation.quantiles", "p 0 to p 1");

    [Fact]
    public void BlocksDivideTheDay() =>
        AssertProblem(TrafficContentLoader.BalancePath, j => j["clock"]!["blockMinutes"] = 7, "$.clock.blockMinutes", "whole blocks");

    [Fact]
    public void QuietTimeRunsAtOneOrFaster() =>
        AssertProblem(TrafficContentLoader.BalancePath, j => j["clock"]!["quietSpeed"] = 0, "$.clock.quietSpeed", "1× or faster");

    [Fact]
    public void EveryArchetypeHasOneRoutingEntry()
    {
        AssertProblem(TrafficContentLoader.BalancePath, j => Archetypes(j).RemoveAt(0), "$.routing.archetypes", "no entry for Cautious");
        AssertProblem(TrafficContentLoader.BalancePath, j => Archetypes(j)[1]!["archetype"] = "cautious", "$.routing.archetypes[1].archetype", "two entries");
    }

    [Fact]
    public void TheAdvisoryAirsWithTheNews() =>
        AssertProblem(TrafficContentLoader.BalancePath, j => j["radio"]!["advisoryEveryMinutes"] = 50, "$.radio.advisoryEveryMinutes", "airs with the news");

    [Fact]
    public void ADriversKnownRoadsAreOnTheMap() =>
        AssertProblem(TrafficContentLoader.DriversPath, j => KnownRoads(j).Add("Nergensweg"), "$.drivers[0].knownRoads[", "no road 'Nergensweg'");

    [Fact]
    public void KnowingAMainRoadIsAWarning()
    {
        var problems = Check(TrafficContentLoader.DriversPath, j => KnownRoads(j).Add("Ringweg"));

        var problem = Assert.Single(problems);
        Assert.Equal(ProblemSeverity.Warning, problem.Severity);
        Assert.Contains("already", problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DriverIdsAreUnique() =>
        AssertProblem(TrafficContentLoader.DriversPath, j => Array(j, "drivers")[1]!["id"] = "tom", "$.drivers[1].id", "two drivers");

    [Fact]
    public void ADriverListensToAStation() =>
        AssertProblem(TrafficContentLoader.DriversPath, j => Array(j, "drivers")[0]!["radio"] = "none", "$.drivers[0].radio", "not set");

    [Fact]
    public void AVehicleTypeHasASize() =>
        AssertProblem(TrafficContentLoader.VehicleTypesPath, j => Array(j, "vehicleTypes")[0]!["size"] = "none", "$.vehicleTypes[0].size", "not set");

    [Fact]
    public void ATemplateUsesOnlyItsOwnTokens()
    {
        AssertProblem(TrafficContentLoader.DriverNotesPath, j => j["via"] = "{driver} {mood}", "$.via", "'{mood}' isn't filled here");
        AssertProblem(TrafficContentLoader.RadioPath, j => j["quiet"] = "quiet on {road}", "$.quiet", "takes no tokens");
    }

    [Fact]
    public void AnUnknownPropertyIsAnError() =>
        AssertProblem(TrafficContentLoader.BalancePath, j => j["traffic"]!["colour"] = "red", "$.traffic.colour", "");

    [Fact]
    public void AMissingFileIsAProblem()
    {
        var source = InMemoryContentSource.FromDirectory(RepoPaths.GameContent);
        source.Remove(TrafficContentLoader.RadioPath);

        var problems = TrafficContentLoader.Check(source, Region.Value);

        var problem = Assert.Single(problems);
        Assert.Equal(TrafficContentLoader.RadioPath, problem.File);
        Assert.Throws<ContentLoadException>(() => TrafficContentLoader.Load(source, Region.Value));
    }

    private static IReadOnlyList<ContentProblem> Check(string file, Action<JsonNode> edit)
    {
        var source = InMemoryContentSource.FromDirectory(RepoPaths.GameContent);
        source.Edit(file, edit);
        var map = file.StartsWith(MapLoader.Folder, StringComparison.Ordinal)
            ? MapLoader.Build(MapFile(source), file)
            : Region.Value;
        return TrafficContentLoader.Check(source, map);
    }

    private static void AssertProblem(string file, Action<JsonNode> edit, string pathPrefix, string message)
    {
        var problems = Check(file, edit);

        Assert.Contains(problems, p => p.Severity == ProblemSeverity.Error && p.File == file
            && p.JsonPath.StartsWith(pathPrefix, StringComparison.Ordinal) && p.Message.Contains(message, StringComparison.Ordinal));
    }

    private static MapFile MapFile(InMemoryContentSource source) =>
        System.Text.Json.JsonSerializer.Deserialize<MapFile>(source.ReadText("maps/region.json"), ContentJson.Options)
        ?? throw new InvalidOperationException("The region is empty.");

    private static JsonArray Array(JsonNode root, string name) => root[name]!.AsArray();

    private static JsonArray Curve(JsonNode root, int index) => root["curves"]![index]!["points"]!.AsArray();

    private static JsonArray Archetypes(JsonNode root) => root["routing"]!["archetypes"]!.AsArray();

    private static JsonArray KnownRoads(JsonNode root) => root["drivers"]![0]!["knownRoads"]!.AsArray();
}
