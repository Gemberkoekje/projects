using System.Text.Json.Nodes;
using GemberMarket.Core.Content;

namespace GemberMarket.Core.Tests;

/// <summary>Loading and validation of the day simulation's content (BUILD_BRIEF §9.3), by breaking the real files on purpose.</summary>
public sealed class GameContentTests
{
    [Fact]
    public void TheRealContentHasNoProblems() =>
        Assert.Empty(GameContentLoader.Check(new DirectoryContentSource(RepoPaths.GameContent)));

    [Fact]
    public void TheRealContentIsMarkedPlaceholder()
    {
        var content = GameContentLoader.Load(new DirectoryContentSource(RepoPaths.GameContent));

        Assert.True(content.Lines.Placeholder);
        Assert.True(content.Stores.Placeholder);
        Assert.True(content.Owners.Placeholder);
        Assert.True(content.CauseTexts.Placeholder);
        Assert.True(content.EventTexts.Placeholder);
        Assert.True(content.RejectionTexts.Placeholder);
        Assert.All(content.Scenarios, s => Assert.True(s.Placeholder));
    }

    [Fact]
    public void ChilledLinesHaveAShelfLife() =>
        AssertProblem(GameContentLoader.LinesPath, j => j["lines"]![3]!.AsObject().Remove("shelfLifeDays"), "$.lines[3].shelfLifeDays", "shelf life");

    [Fact]
    public void AStoreIsAMapStoreSite() =>
        AssertProblem(GameContentLoader.StoresPath, j => j["stores"]![0]!["id"] = "nowhere", "$.stores[0].id", "no store site 'nowhere'");

    [Fact]
    public void AStoresOwnerExists() =>
        AssertProblem(GameContentLoader.StoresPath, j => j["stores"]![0]!["owner"] = "nobody", "$.stores[0].owner", "no owner 'nobody'");

    [Fact]
    public void SlotsDontOverlap() =>
        AssertProblem(GameContentLoader.StoresPath, j => j["stores"]![2]!["slots"]![1] = "09:00-15:00", "$.stores[2].slots[1]", "don't overlap");

    [Fact]
    public void EveryPersonalityHasNumbers() =>
        AssertProblem(TrafficContentLoader.BalancePath, j => j["orders"]!["personalities"]!.AsArray().RemoveAt(0), "$.orders.personalities", "Complainer");

    [Fact]
    public void TheWeekHasSevenDays() =>
        AssertProblem(TrafficContentLoader.BalancePath, j => j["demand"]!["weekdayFactors"]!.AsArray().RemoveAt(6), "$.demand.weekdayFactors", "seven");

    [Fact]
    public void DepotStockArrivesBeforeThePlan() =>
        AssertProblem(TrafficContentLoader.BalancePath, j => j["operations"]!["depotStockArrivesAt"] = "06:00", "$.operations.depotStockArrivesAt", "before the plan");

    [Fact]
    public void ElectricVehiclesHaveARange() =>
        AssertProblem(TrafficContentLoader.VehicleTypesPath, j => j["vehicleTypes"]![0]!.AsObject().Remove("rangeKm"), "$.vehicleTypes[0].rangeKm", "range");

    [Fact]
    public void EveryCauseKindHasAText() =>
        AssertProblem(GameContentLoader.CauseTextsPath, j => j["templates"]!.AsObject().Remove("slotMissed"), "$.templates", "'slotMissed' is missing");

    [Fact]
    public void TemplatesUseOnlyTheGamesTokens() =>
        AssertProblem(GameContentLoader.EventTextsPath, j => j["templates"]!["shelfEmptied"] = "{store}: {mood}", "$.templates.shelfEmptied", "'{mood}'");

    [Fact]
    public void AScenarioUsesKnownStores() =>
        AssertProblem(GameContentLoader.ScenarioPath("baseline"), j => j["stores"]![0] = "atlantis", "$.stores[0]", "no store 'atlantis'");

    [Fact]
    public void AScenariosFleetCarriesEveryTemperatureClassItSells() =>
        AssertProblem(GameContentLoader.ScenarioPath("baseline"), j => j["lines"]!.AsArray().Add("milk"), "$.fleet", "Chilled");

    [Fact]
    public void AScenariosFleetCanReachEveryStore() =>
        AssertProblem(GameContentLoader.ScenarioPath("baseline"), j => j["stores"]!.AsArray().Add("centrum"), "$.stores", "no vehicle in the fleet can reach centrum");

    [Fact]
    public void AnAccidentIsNotAnnounced() =>
        AssertProblem(GameContentLoader.ScenarioPath("baseline"), j => j["incidents"] = JsonNode.Parse(
            """[{"id": "crash", "kind": "accident", "day": 1, "start": "08:00", "end": "09:00", "segments": ["ringweg-1"], "announcedDay": 1}]"""),
            "$.incidents[0].announcedDay", "aren't announced");

    private static void AssertProblem(string file, Action<JsonNode> edit, string pathPrefix, string message)
    {
        var source = InMemoryContentSource.FromDirectory(RepoPaths.GameContent);
        source.Edit(file, edit);
        var problems = GameContentLoader.Check(source);

        Assert.Contains(problems, p => p.Severity == ProblemSeverity.Error && p.File == file
            && p.JsonPath.StartsWith(pathPrefix, StringComparison.Ordinal) && p.Message.Contains(message, StringComparison.Ordinal));
    }
}
