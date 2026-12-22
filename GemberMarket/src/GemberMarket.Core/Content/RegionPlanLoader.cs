using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>Loads the region round a map strictly and checks it against the map.</summary>
public static class RegionPlanLoader
{
    /// <summary>The region round the MVP's map.</summary>
    public const string Path = MapLoader.Folder + "/region-plan.json";

    /// <summary>Loads and checks the plan.</summary>
    /// <param name="source">The content root.</param>
    /// <param name="map">The map in the middle of it.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ContentLoadException">The plan has errors; lists them all.</exception>
    public static RegionPlanFile Load(IContentSource source, RoadMap map)
    {
        var problems = new List<ContentProblem>();
        if (!ContentReader.TryParse<RegionPlanFile>(source, Path, problems, out var plan))
        {
            throw new ContentLoadException(problems);
        }

        ContentReader.ThrowOnErrors(ContentReader.Sorted(RegionPlanValidator.Validate(plan, map, Path)));
        return plan;
    }

    /// <summary>Every problem in the plan, errors first, without throwing.</summary>
    /// <param name="source">The content root.</param>
    /// <param name="map">The map in the middle of it.</param>
    /// <returns>The problems; empty when the plan is clean.</returns>
    public static IReadOnlyList<ContentProblem> Check(IContentSource source, RoadMap map)
    {
        var problems = new List<ContentProblem>();
        if (ContentReader.TryParse<RegionPlanFile>(source, Path, problems, out var plan))
        {
            problems.AddRange(RegionPlanValidator.Validate(plan, map, Path));
        }

        return ContentReader.Sorted(problems);
    }
}
