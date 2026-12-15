namespace GemberMarket.Cli;

/// <summary>Finds the GemberMarket folder (the one holding GemberMarket.sln) from where the CLI runs.</summary>
internal static class RepoLocator
{
    private const string SolutionFile = "GemberMarket.sln";
    private static readonly Lazy<string> RootPath = new(FindRoot);

    /// <summary>The folder holding GemberMarket.sln.</summary>
    public static string Root => RootPath.Value;

    /// <summary>game/content.</summary>
    public static string ContentFolder => Path.Combine(Root, "game", "content");

    /// <summary>out/, for previews and reports; gitignored.</summary>
    public static string OutFolder => Path.Combine(Root, "out");

    private static string FindRoot()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, SolutionFile)))
                {
                    return dir.FullName;
                }
            }
        }

        throw new DirectoryNotFoundException($"{SolutionFile} not found above {Environment.CurrentDirectory} or {AppContext.BaseDirectory}.");
    }
}
