using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>Loads a map strictly, validates it and compiles it into a <see cref="RoadMap"/>.</summary>
public static class MapLoader
{
    /// <summary>The folder maps live in, under the content root.</summary>
    public const string Folder = "maps";

    /// <summary>Loads, validates and compiles content/maps/&lt;id&gt;.json.</summary>
    /// <param name="source">The content root.</param>
    /// <param name="mapId">The map's id, e.g. "region".</param>
    /// <returns>The compiled map.</returns>
    /// <exception cref="ContentLoadException">The map has errors; lists them all.</exception>
    public static RoadMap Load(IContentSource source, string mapId)
    {
        ArgumentNullException.ThrowIfNull(source);
        var path = PathOf(mapId);
        var problems = new List<ContentProblem>();
        if (!ContentReader.TryParse<MapFile>(source, path, problems, out var map))
        {
            throw new ContentLoadException(problems);
        }

        return Build(map, path);
    }

    /// <summary>Every problem in content/maps/&lt;id&gt;.json, errors first, without throwing.</summary>
    /// <param name="source">The content root.</param>
    /// <param name="mapId">The map's id.</param>
    /// <returns>The problems; empty when the map is clean.</returns>
    public static IReadOnlyList<ContentProblem> Check(IContentSource source, string mapId)
    {
        ArgumentNullException.ThrowIfNull(source);
        var path = PathOf(mapId);
        var problems = new List<ContentProblem>();
        if (ContentReader.TryParse<MapFile>(source, path, problems, out var map))
        {
            problems.AddRange(MapValidator.Validate(map, path));
        }

        return ContentReader.Sorted(problems);
    }

    /// <summary>Validates a map record and compiles it.</summary>
    /// <param name="map">The map, e.g. built by a test.</param>
    /// <param name="file">The file it came from, e.g. "maps/region.json"; its name must match the map's id.</param>
    /// <returns>The compiled map.</returns>
    /// <exception cref="ContentLoadException">The map has errors; lists them all.</exception>
    public static RoadMap Build(MapFile map, string file)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(file);
        ContentReader.ThrowOnErrors(ContentReader.Sorted(MapValidator.Validate(map, file)));
        return new RoadMap(map);
    }

    private static string PathOf(string mapId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapId);
        return $"{Folder}/{mapId}.json";
    }
}
