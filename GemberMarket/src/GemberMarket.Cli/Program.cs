using GemberMarket.Core.Content;

namespace GemberMarket.Cli;

/// <summary>The command line over Core (BUILD_BRIEF §8.6). <c>map-svg</c> (M0), <c>route</c> (S1) and <c>run</c> (S2); S4 adds bots.</summary>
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
                "map-svg" when args.Length == 2 => MapSvg(args[1], ""),
                "map-svg" when args.Length == 4 && args[2] == "--area" => MapSvg(args[1], args[3]),
                "route" => RouteCommand.Run(args[1..], Console.Out, Console.Error),
                "run" => RunCommand.Run(args[1..], Console.Out, Console.Error),
                _ => PrintUsage(),
            };
        }
        catch (ContentLoadException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return ContentErrors;
        }
    }

    private static int MapSvg(string mapId, string areaId)
    {
        var map = MapLoader.Load(new DirectoryContentSource(RepoLocator.ContentFolder), mapId);
        if (areaId.Length > 0 && !map.File.Areas.Any(a => a.Id == areaId))
        {
            Console.Error.WriteLine($"Map '{mapId}' has no area '{areaId}'.");
            return Usage;
        }

        Directory.CreateDirectory(RepoLocator.OutFolder);
        var path = Path.Combine(RepoLocator.OutFolder, areaId.Length > 0 ? $"{mapId}-{areaId}.svg" : $"{mapId}.svg");
        File.WriteAllText(path, MapSvgWriter.Write(map, areaId));
        Console.WriteLine($"Wrote {path}: {map.NodeCount} nodes, {map.SegmentCount} segments, {map.File.Lots.Count} lots, {map.File.Sites.Count} sites.");
        return Ok;
    }

    private static int PrintUsage()
    {
        Console.Error.WriteLine("Usage: gembermarket map-svg <map> [--area <id>]    writes out/<map>.svg (or out/<map>-<id>.svg, a close-up of one area) from game/content/maps/<map>.json");
        Console.Error.WriteLine("       " + RouteCommand.Usage);
        Console.Error.WriteLine("       " + RunCommand.Usage);
        return Usage;
    }
}
