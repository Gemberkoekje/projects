namespace GemberMarket.Core.Tests;

/// <summary>Finds the project's folders from the test assembly's location.</summary>
internal static class RepoPaths
{
    private static readonly Lazy<string> RootPath = new(FindRoot);

    /// <summary>The folder holding GemberMarket.sln.</summary>
    public static string Root => RootPath.Value;

    /// <summary>The real game content, game/content.</summary>
    public static string GameContent => Path.Combine(Root, "game", "content");

    /// <summary>Track W's folder, game/world.</summary>
    public static string GameWorld => Path.Combine(Root, "game", "world");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GemberMarket.sln")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException($"GemberMarket.sln not found above {AppContext.BaseDirectory}.");
    }
}
