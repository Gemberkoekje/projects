using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace GpuStick.Cli;

/// <summary>
/// What a test needs on the second PC: the files of its project, what --with names, and its variables. The project goes along
/// without what git ignores: that is often made by a build, and may hold secrets.
/// </summary>
internal sealed class Luggage
{
    private const string JavaHome = "JAVA_HOME";

    /// <summary>These change what a test does, so they always go along. Others may hold secrets, so the session has to name them.</summary>
    private static readonly string[] Usual = ["JAVA_TOOL_OPTIONS", "JAVA_OPTS", "GRADLE_OPTS"];

    private readonly string folder = Environment.CurrentDirectory;
    private readonly RunRequest request;

    /// <summary>The paths of --with, in full. What is in the project itself goes along with that.</summary>
    private readonly string[] with;

    /// <summary>Initializes a new instance of the <see cref="Luggage" /> class.</summary>
    /// <param name="request">What to run.</param>
    public Luggage(RunRequest request)
    {
        this.request = request;
        with = [.. request.With.Select(w => Path.TrimEndingDirectorySeparator(Path.GetFullPath(w))).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The variables that go along, as they are here.</summary>
    public IReadOnlyDictionary<string, string> Variables
        => Usual.Concat(request.Variables).Distinct(StringComparer.OrdinalIgnoreCase).Where(IsSet).ToDictionary(v => v, Value, StringComparer.OrdinalIgnoreCase);

    private string[] Outside => Array.FindAll(with, w => !IsInProject(w));

    /// <summary>
    /// Finds what would go wrong there because the session forgot something. It hears that right away, and not only when the
    /// second PC happens to be the one that runs the test.
    /// </summary>
    /// <returns>What is wrong.</returns>
    public IReadOnlyList<string> Problems()
    {
        var map = Map([folder, .. Outside]);
        return
        [
            .. with.Where(w => !Path.Exists(w)).Select(w => $"--with {w}: there is no such file or folder."),
            .. request.Variables.Where(v => !IsSet(v)).Select(v => $"--env {v}: there is no such variable."),
            .. IsSet(JavaHome) && JavaVersion.Of(Value(JavaHome)) == 0 ? [$"JAVA_HOME is {Value(JavaHome)}, and that doesn't say which Java it is."] : Array.Empty<string>(),
            .. request.Command.SelectMany(map.Missing).Select(p => $"The command names {p}, which the second PC doesn't have. {Advice}"),
            .. Variables.SelectMany(v => map.Missing(v.Value), (v, p) => $"{v.Key} names {p}, which the second PC doesn't have. {Advice}"),
        ];
    }

    /// <summary>Lists everything, as it is now.</summary>
    /// <param name="job">The job.</param>
    /// <returns>The list, or a message of why it can't go.</returns>
    public Result<ThereHello> Pack(JobId job)
    {
        var project = Project();
        return project.IsValid
            ? Result.For(new ThereHello { Job = job, Project = project.Value.Name, Java = Java(), Bundles = [new Bundle { Name = string.Empty, Files = [.. project.Value.Files, .. with.Where(IsInProject).SelectMany(w => FilesOf(w, folder))] }, .. Outside.Select(Bundle)] })
            : Result.WithMessages<ThereHello>(project.Messages);
    }

    /// <summary>Gives the full path here of each file, in the order of the list.</summary>
    /// <param name="hello">The list.</param>
    /// <returns>The paths.</returns>
    public IReadOnlyList<string> Paths(ThereHello hello)
    {
        string[] roots = [folder, .. Outside.Select(ParentOf)];
        return [.. hello.Bundles.Zip(roots).SelectMany(b => b.First.Files, (b, f) => Path.Combine(b.Second, f.Path))];
    }

    /// <summary>Makes the command for the second PC.</summary>
    /// <param name="welcome">Where everything is there.</param>
    /// <returns>The command, with its variables.</returns>
    public ThereStart Unpack(ThereWelcome welcome)
    {
        var map = Map(welcome.Places);
        var variables = Variables.ToDictionary(v => v.Key, v => map.Map(v.Value), StringComparer.OrdinalIgnoreCase);
        if (welcome.JavaHome.Length > 0)
        {
            variables[JavaHome] = welcome.JavaHome;
        }

        return new ThereStart { Command = [.. request.Command.Select(map.Map)], Variables = variables, IsMerged = Output.IsMerged() };
    }

    private const string Advice = "Add --with and its full path, or leave out --anywhere.";

    private static bool IsSet(string variable) => Value(variable).Length > 0;

    private static string Value(string variable) => Environment.GetEnvironmentVariable(variable) ?? string.Empty;

    /// <summary>The Java that the command would get here: a script such as gradlew takes the one on the path without JAVA_HOME.</summary>
    private static int Java() => IsSet(JavaHome)
        ? JavaVersion.Of(Value(JavaHome))
        : JavaVersion.Of(Path.GetFullPath(Path.Combine(Launcher.Find("java"), "..", "..")));

    private static string ParentOf(string path) => Path.GetDirectoryName(path) ?? path;

    private static Bundle Bundle(string path) => new() { Name = Path.GetFileName(path), Files = [.. FilesOf(path, ParentOf(path))] };

    private static IEnumerable<SentFile> FilesOf(string path, string root)
    {
        var all = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        return (Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", all) : [path]).SelectMany(f => Look(root, Path.GetRelativePath(root, f)));
    }

    /// <summary>Describes a file, or gives nothing when it isn't there: git also lists a file that was just removed.</summary>
    private static IEnumerable<SentFile> Look(string root, string path)
    {
        var file = new FileInfo(Path.Combine(root, path));
        return file.Exists ? [new SentFile(path, file.Length, file.LastWriteTimeUtc.Ticks)] : [];
    }

    private static (int ExitCode, string Output) Git(params string[] arguments)
    {
        using var git = new Process { StartInfo = new ProcessStartInfo(Launcher.Find("git"), arguments) { RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, CreateNoWindow = true } };
        try
        {
            git.Start();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return (-1, ex.Message);
        }

        git.ErrorDataReceived += (_, _) => { };
        git.BeginErrorReadLine();
        var output = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        return (git.ExitCode, output);
    }

    /// <summary>Lists what git would keep of the current folder. Without a repository, .gitignore files still count.</summary>
    private Result<(string Name, IReadOnlyList<SentFile> Files)> Project()
    {
        var (exit, where) = Git("rev-parse", "--path-format=absolute", "--git-common-dir", "--show-prefix");
        var lines = where.Split('\n', StringSplitOptions.TrimEntries);
        var isRepository = exit == 0;
        var none = Path.Combine(AppFolder.Home, "no-repository.git");
        if (!isRepository && !Directory.Exists(none))
        {
            _ = Git("init", "-q", "--bare", none);
        }

        var (listed, output) = isRepository
            ? Git("ls-files", "-z", "--cached", "--others", "--exclude-standard")
            : Git("--git-dir", none, "--work-tree", folder, "ls-files", "-z", "--others", "--exclude-standard");
        SentFile[] files = [.. output.Split('\0', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).SelectMany(f => Look(folder, f))];
        if (listed != 0 || files.Length == 0)
        {
            return Result.WithMessages<(string, IReadOnlyList<SentFile>)>(ValidationMessage.Error(listed == 0 ? "Git keeps no files in this folder." : "Git can't list the files of this folder."));
        }

        // All worktrees of a repository have the same name, so they use the same copies there.
        var name = isRepository ? Name(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(lines[0], ".."))), lines[1]) : Name(folder, string.Empty);
        return Result.For((name, (IReadOnlyList<SentFile>)files));
    }

    /// <summary>Makes a short name that is good for a folder, and different for each project.</summary>
    private static string Name(string path, string below)
    {
        var name = string.Concat(Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.Combine(path, below))).Where(char.IsAsciiLetterOrDigit).Take(20));
        return $"{name}-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{path}|{below}".ToUpperInvariant())))[..8]}";
    }

    private bool IsInProject(string path) => path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Makes the map from here to there.</summary>
    /// <param name="places">Where the project and each path of --with outside it are there.</param>
    private PathMap Map(IReadOnlyList<string> places)
    {
        var map = new PathMap();
        foreach (var (from, to) in Outside.Prepend(folder).Zip(places))
        {
            map.Add(from, to);
        }

        return map;
    }
}
