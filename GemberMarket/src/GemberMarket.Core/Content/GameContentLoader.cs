using System.Diagnostics.CodeAnalysis;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>Loads and checks all content for the day simulation (BUILD_BRIEF §7.1, §9.3): the map, the region round it, the traffic content and S2's files.</summary>
public static class GameContentLoader
{
    /// <summary>The map every MVP scenario is played on.</summary>
    public const string RegionMap = "region";

    /// <summary>Product lines.</summary>
    public const string LinesPath = "lines.json";

    /// <summary>Stores.</summary>
    public const string StoresPath = "stores.json";

    /// <summary>Owners.</summary>
    public const string OwnersPath = "owners.json";

    /// <summary>The folder of scenario files.</summary>
    public const string ScenariosFolder = "scenarios";

    /// <summary>Cause texts.</summary>
    public const string CauseTextsPath = "text/causes.json";

    /// <summary>Failure and feed texts.</summary>
    public const string EventTextsPath = "text/events.json";

    /// <summary>Rejection texts.</summary>
    public const string RejectionTextsPath = "text/rejections.json";

    /// <summary>The planning screen's texts.</summary>
    public const string UiTextsPath = "text/ui.json";

    /// <summary>Loads everything, or throws with every problem found.</summary>
    /// <param name="source">The content folder.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ContentLoadException">The content has errors.</exception>
    public static GameContent Load(IContentSource source)
    {
        var map = MapLoader.Load(source, RegionMap);
        var plan = RegionPlanLoader.Load(source, map);
        var traffic = TrafficContentLoader.Load(source, map);
        var problems = new List<ContentProblem>();
        if (!TryRead(source, map, plan, traffic, problems, out var content))
        {
            throw new ContentLoadException(ContentReader.Sorted(problems));
        }

        problems.AddRange(GameContentValidator.Validate(content));
        ContentReader.ThrowOnErrors(ContentReader.Sorted(problems));
        return content;
    }

    /// <summary>Every problem in the content, without throwing.</summary>
    /// <param name="source">The content folder.</param>
    /// <returns>Errors first.</returns>
    public static IReadOnlyList<ContentProblem> Check(IContentSource source)
    {
        var problems = new List<ContentProblem>(MapLoader.Check(source, RegionMap));
        if (problems.Any(p => p.Severity == ProblemSeverity.Error))
        {
            return ContentReader.Sorted(problems);
        }

        var map = MapLoader.Load(source, RegionMap);
        problems.AddRange(RegionPlanLoader.Check(source, map));
        problems.AddRange(TrafficContentLoader.Check(source, map));
        if (problems.Any(p => p.Severity == ProblemSeverity.Error))
        {
            return ContentReader.Sorted(problems);
        }

        if (TryRead(source, map, RegionPlanLoader.Load(source, map), TrafficContentLoader.Load(source, map), problems, out var content))
        {
            problems.AddRange(GameContentValidator.Validate(content));
        }

        return ContentReader.Sorted(problems);
    }

    private static bool TryRead(
        IContentSource source, RoadMap map, RegionPlanFile plan, TrafficContent traffic, List<ContentProblem> problems, [MaybeNullWhen(false)] out GameContent content)
    {
        ArgumentNullException.ThrowIfNull(source);
        content = null;
        ContentReader.TryParse<LinesFile>(source, LinesPath, problems, out var lines);
        ContentReader.TryParse<StoresFile>(source, StoresPath, problems, out var stores);
        ContentReader.TryParse<OwnersFile>(source, OwnersPath, problems, out var owners);
        ContentReader.TryParse<TemplatesFile>(source, CauseTextsPath, problems, out var causes);
        ContentReader.TryParse<TemplatesFile>(source, EventTextsPath, problems, out var events);
        ContentReader.TryParse<TemplatesFile>(source, RejectionTextsPath, problems, out var rejections);
        ContentReader.TryParse<TemplatesFile>(source, UiTextsPath, problems, out var ui);
        var scenarios = new List<ScenarioFile>();
        var scenariosRead = true;
        foreach (var path in source.ListJsonFiles(ScenariosFolder).Order(StringComparer.Ordinal))
        {
            if (ContentReader.TryParse<ScenarioFile>(source, path, problems, out var scenario))
            {
                scenarios.Add(scenario);
            }
            else
            {
                scenariosRead = false;
            }
        }

        if (lines is null || stores is null || owners is null || causes is null || events is null || rejections is null || ui is null || !scenariosRead)
        {
            return false;
        }

        content = new GameContent
        {
            Map = map,
            RegionPlan = plan,
            Traffic = traffic,
            Lines = lines,
            Stores = stores,
            Owners = owners,
            Scenarios = scenarios,
            CauseTexts = causes,
            EventTexts = events,
            RejectionTexts = rejections,
            UiTexts = ui,
        };
        return true;
    }

    /// <summary>The path of a scenario's file.</summary>
    /// <param name="id">The scenario's id.</param>
    /// <returns>Such as <c>scenarios/baseline.json</c>.</returns>
    public static string ScenarioPath(string id) => $"{ScenariosFolder}/{id}.json";
}
