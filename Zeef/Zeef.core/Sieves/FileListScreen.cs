using System.Text.RegularExpressions;

namespace Zeef.core.Sieves;

/// <summary>
/// Sieve 3 of the software path (DESIGN.md 4.3): the torrent's file list, read after the metadata
/// arrives and before any payload. It rejects the patterns of malware fakes and deselects ad files.
/// Executables, installers, disc images and archives are allowed here: sieve 4 scans them.
/// </summary>
/// <remarks>
/// Not adjustable on the Regels page: these are safety rules (DESIGN.md 4.6).
/// </remarks>
public static partial class FileListScreen
{
    /// <summary>The file list may differ this much from the size the indexer listed.</summary>
    internal const double SizeTolerance = 0.10;

    /// <summary>Shortcuts and scripts that installers don't ship: one of these rejects the torrent.</summary>
    internal static readonly IReadOnlySet<string> ForbiddenExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".lnk", ".scr", ".pif", ".hta", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".reg", ".cpl",
    };

    /// <summary>Extensions that run something; behind a second extension they are a disguise.</summary>
    private static readonly IReadOnlySet<string> RunnableExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".com", ".bat", ".cmd", ".scr", ".ps1", ".jar",
    };

    /// <summary>Extensions a disguised program pretends to have.</summary>
    private static readonly IReadOnlySet<string> DecoyExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".txt", ".nfo", ".jpg", ".jpeg", ".png", ".gif", ".mp3", ".mp4", ".mkv", ".avi",
        ".iso", ".img", ".bin", ".zip", ".rar", ".7z",
    };

    private static readonly IReadOnlySet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".avi", ".wmv", ".mov", ".flv", ".webm",
    };

    /// <summary>Inspects a torrent's file list.</summary>
    /// <param name="files">Every file in the torrent.</param>
    /// <param name="listedSize">The size the indexer listed, in bytes; 0 when unknown.</param>
    /// <returns>Accepted with the files to deselect, or rejected with every reason.</returns>
    public static FileListVerdict Inspect(IReadOnlyCollection<FileEntry> files, long listedSize)
    {
        ArgumentNullException.ThrowIfNull(files);

        if (files.Count == 0)
        {
            return Reject(["De torrent bevat geen bestanden."]);
        }

        var reasons = new List<string>();
        foreach (var file in files)
        {
            reasons.AddRange(Rejects(file));
        }

        var total = files.Sum(f => f.Size);
        if (listedSize > 0 && Math.Abs(total - listedSize) > listedSize * SizeTolerance)
        {
            reasons.Add($"De bestanden zijn samen {ByteSize.Format(total)}, de indexer zei {ByteSize.Format(listedSize)}.");
        }

        if (reasons.Count > 0)
        {
            return Reject(reasons);
        }

        var deselected = files.Where(IsJunk).Select(f => f.Index).ToArray();
        if (deselected.Length == files.Count)
        {
            return Reject(["Na het weglaten van reclame en snelkoppelingen blijft er niets over."]);
        }

        return new FileListVerdict { Accepted = true, Deselected = deselected };
    }

    /// <summary>Whether a file name is a password lure: "password.txt", "how to unlock", and the like.</summary>
    /// <param name="name">The file name.</param>
    /// <returns>True for a lure.</returns>
    public static bool IsPasswordLure(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return PasswordPattern().IsMatch(name);
    }

    private static IEnumerable<string> Rejects(FileEntry file)
    {
        var name = file.Name;
        var extension = Extension(name);

        if (ForbiddenExtensions.Contains(extension))
        {
            yield return $"Verboden bestandstype ({extension}): {file.Path}";
        }

        if (IsDisguised(name, extension))
        {
            yield return $"Programma vermomd met een dubbele extensie: {file.Path}";
        }

        if (IsPasswordLure(name))
        {
            yield return $"Wachtwoord-lokker: {file.Path}";
        }
    }

    /// <summary>
    /// <c>setup.pdf.exe</c>, <c>game.iso   .exe</c>, or a right-to-left override that turns
    /// <c>exe.pdf</c> around on screen.
    /// </summary>
    private static bool IsDisguised(string name, string extension)
    {
        if (name.Contains('\u202E', StringComparison.Ordinal))
        {
            return true;
        }

        if (!RunnableExtensions.Contains(extension))
        {
            return false;
        }

        var stem = name[..^extension.Length];
        return stem.EndsWith(' ') || stem.EndsWith('.') || DecoyExtensions.Contains(Extension(stem.TrimEnd()));
    }

    /// <summary>Internet shortcuts, ad text files and promo videos named after a website.</summary>
    private static bool IsJunk(FileEntry file)
    {
        var name = file.Name;
        var extension = Extension(name);

        if (string.Equals(extension, ".url", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var advertises = WebsitePattern().IsMatch(name[..^extension.Length]);
        return advertises && (string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase) || VideoExtensions.Contains(extension));
    }

    private static string Extension(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot <= 0 ? string.Empty : name[dot..].TrimEnd();
    }

    private static FileListVerdict Reject(IReadOnlyList<string> reasons) => new() { Accepted = false, Reasons = reasons };

    [GeneratedRegex(@"pass(word|wort|wd)|wachtwoord|unlock", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PasswordPattern();

    [GeneratedRegex(@"(^|[^a-z0-9])(downloaded from|visit|www\.|[a-z0-9-]+\.(com|net|org|to|io|cc|xyz|me|info|biz|ru|tv|club|site|top|ws|se|is|lol|li|nl)([^a-z0-9]|$))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebsitePattern();
}
