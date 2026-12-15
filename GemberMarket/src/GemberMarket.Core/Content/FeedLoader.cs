using GemberMarket.Core.Map;
using GemberMarket.Core.Visual;

namespace GemberMarket.Core.Content;

/// <summary>Loads a scripted feed strictly and checks it against its map.</summary>
public static class FeedLoader
{
    /// <summary>The folder feeds live in, under game/world.</summary>
    public const string Folder = "feeds";

    /// <summary>Loads feeds/&lt;id&gt;.json and compiles it for <paramref name="map"/>.</summary>
    /// <param name="source">The world folder, game/world.</param>
    /// <param name="feedId">The feed's id.</param>
    /// <param name="map">The map it runs on.</param>
    /// <returns>The feed.</returns>
    /// <exception cref="ContentLoadException">The script has errors; lists them all.</exception>
    public static ScriptedFeed Load(IContentSource source, string feedId, RoadMap map)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(feedId);
        var path = $"{Folder}/{feedId}.json";
        var problems = new List<ContentProblem>();
        if (!ContentReader.TryParse<FeedScript>(source, path, problems, out var script))
        {
            throw new ContentLoadException(problems);
        }

        return Build(script, map, path);
    }

    /// <summary>Checks a script against its map and compiles it.</summary>
    /// <param name="script">The script, e.g. built by a test.</param>
    /// <param name="map">The map it runs on.</param>
    /// <param name="file">The file it came from; its name must match the script's id.</param>
    /// <returns>The feed.</returns>
    /// <exception cref="ContentLoadException">The script has errors; lists them all.</exception>
    public static ScriptedFeed Build(FeedScript script, RoadMap map, string file)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(file);
        ContentReader.ThrowOnErrors(ContentReader.Sorted(FeedValidator.Validate(script, map, file)));
        return new ScriptedFeed(script, map);
    }
}
