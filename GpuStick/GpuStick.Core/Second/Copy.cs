using System.Text.Json;

namespace GpuStick.Core.Second;

/// <summary>
/// The copy of a project on the second PC. It stays there between tests, so only what changed has to go over, and a build tool
/// finds its earlier work. Files that a build or a test wrote there are left alone. Not thread safe.
/// </summary>
/// <param name="folder">The folder with the copy. What was copied is kept in a file next to it.</param>
public sealed class Copy(string folder)
{
    private readonly string list = folder + ".files.json";

    /// <summary>The folder.</summary>
    public string Folder => folder;

    /// <summary>Removes the files that are gone from the project, and finds the ones that have to be copied.</summary>
    /// <param name="files">The files of the project now.</param>
    /// <returns>The places in the list of the files that are new or different.</returns>
    /// <exception cref="InvalidDataException">When a file would end up outside the folder.</exception>
    public IReadOnlyList<int> Prepare(IReadOnlyList<SentFile> files)
    {
        Directory.CreateDirectory(folder);
        var paths = files.Select(f => PathOf(f.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var before = Known();

        // Written before anything changes. If the copying stops halfway, everything that is there is still known.
        File.WriteAllText(list, JsonSerializer.Serialize(before.Union(files.Select(f => f.Path))));
        foreach (var gone in before.Select(PathOf).Where(p => !paths.Contains(p)))
        {
            Remove(gone);
        }

        return [.. Enumerable.Range(0, files.Count).Where(i => !IsSame(files[i]))];
    }

    /// <summary>Opens a file of the copy to write it.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The file, empty.</returns>
    /// <exception cref="InvalidDataException">When it would end up outside the folder.</exception>
    public FileStream Create(SentFile file)
    {
        var path = PathOf(file.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? folder);
        if (File.Exists(path))
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }

        return new FileStream(path, FileMode.Create, FileAccess.Write);
    }

    /// <summary>Gives a file its time, after writing it: that shows the next time that it is the same.</summary>
    /// <param name="file">The file.</param>
    public void Finish(SentFile file) => File.SetLastWriteTimeUtc(PathOf(file.Path), new DateTime(file.Time, DateTimeKind.Utc));

    /// <summary>Takes note of what the copy has now that it is complete.</summary>
    /// <param name="files">The files.</param>
    public void Complete(IReadOnlyList<SentFile> files) => File.WriteAllText(list, JsonSerializer.Serialize(files.Select(f => f.Path)));

    private HashSet<string> Known()
    {
        try
        {
            return JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(list)) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return [];
        }
    }

    private bool IsSame(SentFile file)
    {
        var there = new FileInfo(PathOf(file.Path));
        return there.Exists && there.Length == file.Size && there.LastWriteTimeUtc.Ticks == file.Time;
    }

    private string PathOf(string file)
    {
        var path = Path.GetFullPath(Path.Combine(folder, file));
        return path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? path
            : throw new InvalidDataException($"{file} isn't in the project.");
    }

    /// <summary>Removes a file, and the folders that are empty without it.</summary>
    private void Remove(string path)
    {
        if (File.Exists(path))
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }

        for (var above = Path.GetDirectoryName(path) ?? folder; above.Length > folder.Length && Directory.Exists(above) && !Directory.EnumerateFileSystemEntries(above).Any(); above = Path.GetDirectoryName(above) ?? folder)
        {
            Directory.Delete(above);
        }
    }
}
