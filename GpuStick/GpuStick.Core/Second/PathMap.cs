using System.Text.RegularExpressions;

namespace GpuStick.Core.Second;

/// <summary>
/// Changes the paths in a command into the ones on the second PC. Also finds the paths that nobody copied, because a test that
/// names one of those would fail there. Not thread safe.
/// </summary>
public sealed partial class PathMap
{
    private readonly List<(string From, string To)> known = [];

    /// <summary>Adds a file or folder that goes along.</summary>
    /// <param name="from">Its full path here.</param>
    /// <param name="to">Its full path there.</param>
    public void Add(string from, string to)
    {
        known.Add((from.TrimEnd('\\', '/'), to.TrimEnd('\\', '/')));

        // The longest first: a folder can be inside another one.
        known.Sort((a, b) => b.From.Length.CompareTo(a.From.Length));
    }

    /// <summary>Changes the paths in a text. It keeps their kind of slashes: Java wants forward ones in some places.</summary>
    /// <param name="text">The text, such as "-Dfile=C:/work/x.txt".</param>
    /// <returns>The text for the second PC.</returns>
    public string Map(string text) => PathPattern().Replace(text, m => MapStart(m.Value));

    /// <summary>Finds what the second PC doesn't have.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The paths in it that don't go along.</returns>
    public IReadOnlyList<string> Missing(string text) =>
    [
        .. PathPattern().Matches(text).Select(m => m.Value).Where(p => !known.Exists(k => IsIn(p, k.From))).Select(p => p.Split(" -")[0].TrimEnd()),
        .. UpPattern().Matches(text).Select(m => m.Groups["up"].Value),
    ];

    private static bool IsIn(string path, string folder)
        => path.Length >= folder.Length
        && Same(path[..folder.Length], folder)
        && (path.Length == folder.Length || !IsPartOfName(path[folder.Length]));

    private static bool Same(string path, string other) => path.Replace('/', '\\').Equals(other.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a name goes on with this: C:\work is in C:\work\x, but not in C:\work2 or C:\work.old.</summary>
    private static bool IsPartOfName(char next) => char.IsLetterOrDigit(next) || next is '_' or '-' or '.' or '~';

    private string MapStart(string path)
    {
        foreach (var (from, to) in known.Where(k => IsIn(path, k.From)))
        {
            return (path[..from.Length].Contains('/') ? to.Replace('\\', '/') : to) + path[from.Length..];
        }

        return path;
    }

    /// <summary>
    /// A path on a drive, until the next one starts. The letter may not follow another one, or "http://x" would be a path on
    /// drive P.
    /// </summary>
    [GeneratedRegex("""(?<![A-Za-z0-9])[A-Za-z]:[\\/]((?![A-Za-z]:[\\/])[^"'<>|*?;,\r\n])*""", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex PathPattern();

    /// <summary>A path that goes up from the current folder.</summary>
    [GeneratedRegex("""(^|[=\s"',;])(?<up>\.\.([\\/][^\s"',;]*|(?=$|[\s"',;])))""", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex UpPattern();
}
