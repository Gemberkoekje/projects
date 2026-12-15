using GemberMarket.Core.Content;

namespace GemberMarket.Cli;

/// <summary>The command line over Core (BUILD_BRIEF §8.6). M0 has <c>map-svg</c>; later milestones add run, bots and route.</summary>
public static class Program
{
    private const int Ok = 0;
    private const int ContentErrors = 1;
    private const int Usage = 2;

    /// <summary>Runs one command.</summary>
    /// <param name="args">The command and its arguments.</param>
    /// <returns>0 on success, 1 when content has errors, 2 for a usage mistake.</returns>
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Length == 0)
        {
            return PrintUsage();
        }

        try
        {
            return args[0] switch
            {
                "map-svg" when args.Length == 2 => MapSvg(args[1]),
                _ => PrintUsage(),
            };
        }
        catch (ContentLoadException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return ContentErrors;
        }
    }

    private static int MapSvg(string mapId)
    {
        var map = MapLoader.Load(new DirectoryContentSource(RepoLocator.ContentFolder), mapId);
        Directory.CreateDirectory(RepoLocator.OutFolder);
        var path = Path.Combine(RepoLocator.OutFolder, $"{mapId}.svg");
        File.WriteAllText(path, MapSvgWriter.Write(map));
        Console.WriteLine($"Wrote {path}: {map.NodeCount} nodes, {map.SegmentCount} segments, {map.File.Lots.Count} lots, {map.File.Sites.Count} sites.");
        return Ok;
    }

    private static int PrintUsage()
    {
        Console.Error.WriteLine("Usage: gembermarket map-svg <map>    writes out/<map>.svg from game/content/maps/<map>.json");
        return Usage;
    }
}
