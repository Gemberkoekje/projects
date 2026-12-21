using System.Text.RegularExpressions;

namespace Zeef.core.Sieves;

/// <summary>Where a promoted release lands: <c>Software/&lt;release&gt;/…</c> or <c>Games/&lt;release&gt;/…</c> (DESIGN.md 5.2).</summary>
public static partial class LibraryLayout
{
    /// <summary>The library folder of a category, relative to the share.</summary>
    /// <param name="category">Software or a game.</param>
    /// <returns><c>Software</c> or <c>Games</c>.</returns>
    public static string Folder(Category category) => category switch
    {
        Category.Software => "Software",
        Category.Games => "Games",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "A download is software or a game."),
    };

    /// <summary>The release's own folder, relative to the share, e.g. <c>Software/Tool v2.1</c>.</summary>
    /// <param name="category">Software or a game.</param>
    /// <param name="title">The release name.</param>
    /// <returns>The folder, with forward slashes.</returns>
    public static string ReleaseFolder(Category category, string title)
    {
        ArgumentNullException.ThrowIfNull(title);

        // No path characters, no runs of spaces, and no leading or trailing dots or spaces: ".." is
        // not a folder name, and Windows (SMB) can't open one that ends in a dot.
        var name = Whitespace().Replace(UnsafeCharacters().Replace(title, " "), " ").Trim('.', ' ');
        if (name.Length > 120)
        {
            name = name[..120].Trim('.', ' ');
        }

        return $"{Folder(category)}/{(name.Length == 0 ? "Zonder naam" : name)}";
    }

    /// <summary>
    /// Where each wanted file goes inside the release folder. A torrent that wraps everything in one
    /// top folder loses that folder, so <c>Tool/setup.exe</c> lands as <c>Software/Tool/setup.exe</c>,
    /// not <c>Software/Tool/Tool/setup.exe</c>.
    /// </summary>
    /// <param name="files">The wanted files.</param>
    /// <returns>Per file its path in the torrent and its path inside the release folder.</returns>
    public static IReadOnlyList<(string Source, string Target)> Targets(IReadOnlyCollection<FileEntry> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        var top = files.Select(f => f.Path.Split('/')).ToArray();
        var shared = top.Length > 0 && top.All(p => p.Length > 1) && top.Select(p => p[0]).Distinct(StringComparer.Ordinal).Count() == 1;

        return [.. files.Select(f => (f.Path, shared ? f.Path[(f.Path.IndexOf('/') + 1)..] : f.Path))];
    }

    [GeneratedRegex(@"[<>:""/\\|?*\x00-\x1F]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UnsafeCharacters();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Whitespace();
}
