namespace GpuStick.Cli;

/// <summary>
/// Where gpu keeps things on the second PC: a copy of each project, a folder for each job, and the versions of gpu itself.
/// </summary>
internal static class ThereFolders
{
    private const int MostCopies = 8;

    /// <summary>How long to keep the copy of a project that nobody tests any more. It can be more than a GB with its builds.</summary>
    private static readonly TimeSpan KeepProject = TimeSpan.FromDays(14);

    /// <summary>How long to keep the output of a job whose session never came back for it.</summary>
    private static readonly TimeSpan KeepJob = TimeSpan.FromDays(1);

    private static readonly string Copies = Path.Combine(AppFolder.Home, "projects");
    private static readonly string Jobs = Path.Combine(AppFolder.Home, "jobs");
    private static readonly string Versions = Path.Combine(AppFolder.Home, "gpu");

    /// <summary>The time, as Windows keeps it for files.</summary>
    public static DateTime Now => TimeProvider.System.GetUtcNow().UtcDateTime;

    /// <summary>The folder of a job.</summary>
    /// <param name="job">The job.</param>
    /// <returns>The path.</returns>
    public static string Job(JobId job) => Path.Combine(Jobs, job.Value.ToString("N"));

    /// <summary>
    /// Finds a copy of a project that no other test uses, or makes a new one. Sessions with their own copy of the same
    /// repository share them, so a new session doesn't start from nothing.
    /// </summary>
    /// <param name="project">The name of the project.</param>
    /// <returns>The copy, and the hold on it. Nobody else gets it before that is released and its test is done.</returns>
    /// <exception cref="IOException">When all of them are in use.</exception>
    public static (string Folder, FileStream Hold) Claim(string project)
    {
        Directory.CreateDirectory(Copies);
        for (var number = 1; number <= MostCopies; number++)
        {
            var folder = Path.Combine(Copies, string.Create(CultureInfo.InvariantCulture, $"{project}-{number}"));
            if (!IsHeld(InUse(folder)) && TryHold(folder + ".copying", out var hold))
            {
                // Somebody else may have started a test there just before we got hold of it.
                if (!IsHeld(InUse(folder)))
                {
                    return (folder, hold);
                }

                hold.Dispose();
            }
        }

        throw new IOException("All its copies are in use there.");
    }

    /// <summary>The file that a test holds as long as it uses a copy.</summary>
    /// <param name="folder">The folder of the copy.</param>
    /// <returns>The path.</returns>
    public static string InUse(string folder) => folder + ".in-use";

    /// <summary>Takes a file, so that others can see that we are there. Windows lets go of it when this process ends, however that happens.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The hold on it.</returns>
    public static FileStream Hold(string path) => new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

    /// <summary>Tells whether a process holds a file.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True when one does.</returns>
    public static bool IsHeld(string path)
    {
        if (!File.Exists(path) || !TryHold(path, out var hold))
        {
            return File.Exists(path);
        }

        hold.Dispose();
        return false;
    }

    /// <summary>Finds a Java.</summary>
    /// <param name="version">Its main version.</param>
    /// <returns>Its folder, or an empty string when it isn't there.</returns>
    public static string Java(int version)
    {
        string[] places =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Eclipse Adoptium"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Java"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gradle", "jdks"),
        ];

        return places.Where(Directory.Exists).SelectMany(Directory.GetDirectories).FirstOrDefault(d => JavaVersion.Of(d) == version, string.Empty);
    }

    /// <summary>Removes what nobody needs any more. What is in use stays.</summary>
    public static void Clean()
    {
        foreach (var job in Old(Jobs, KeepJob).Where(j => !IsHeld(Path.Combine(j, "running"))))
        {
            Try(() => Directory.Delete(job, recursive: true));
        }

        foreach (var version in Old(Versions, KeepJob).Where(v => !AppContext.BaseDirectory.StartsWith(v, StringComparison.OrdinalIgnoreCase)))
        {
            Try(() => Directory.Delete(version, recursive: true));
        }

        foreach (var hold in Files(Copies, "*.copying").Where(f => File.GetLastWriteTimeUtc(f) < Now - KeepProject))
        {
            Try(() => Forget(hold[..^".copying".Length]));
        }
    }

    private static void Forget(string project)
    {
        if (IsHeld(InUse(project)) || !TryHold(project + ".copying", out var hold))
        {
            return;
        }

        using (hold)
        {
            foreach (var folder in new[] { project, project + ".with" }.Where(Directory.Exists))
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        foreach (var file in Files(Copies, Path.GetFileName(project) + ".*"))
        {
            File.Delete(file);
        }
    }

    private static bool TryHold(string path, out FileStream hold)
    {
        try
        {
            hold = Hold(path);
            return true;
        }
        catch (IOException)
        {
            hold = null;
            return false;
        }
    }

    private static IEnumerable<string> Old(string folder, TimeSpan age)
        => Directory.Exists(folder) ? Directory.GetDirectories(folder).Where(d => Directory.GetLastWriteTimeUtc(d) < Now - age) : [];

    private static string[] Files(string folder, string pattern) => Directory.Exists(folder) ? Directory.GetFiles(folder, pattern) : [];

    /// <summary>Tidying up is never worth a failure. What can't be removed now, can be the next time.</summary>
    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Something still uses it.
        }
    }
}
