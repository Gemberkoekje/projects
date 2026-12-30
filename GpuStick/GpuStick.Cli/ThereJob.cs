using System.Text.Json;

namespace GpuStick.Cli;

/// <summary>What a test on the second PC runs. It is in a file, for the process that lives on without a connection.</summary>
internal sealed record ThereTask
{
    /// <summary>The program and its arguments.</summary>
    public required IReadOnlyList<string> Command { get; init; }

    /// <summary>The variables it needs.</summary>
    public required IReadOnlyDictionary<string, string> Variables { get; init; }

    /// <summary>The folder it runs in.</summary>
    public required string Folder { get; init; }

    /// <summary>Whether its output and its errors go to the same file.</summary>
    public required bool IsMerged { get; init; }
}

/// <summary>How a test on the second PC ended.</summary>
internal sealed record ThereResult
{
    /// <summary>The exit code.</summary>
    public required int ExitCode { get; init; }

    /// <summary>The most memory it used, in GB.</summary>
    public required double MostMemory { get; init; }

    /// <summary>Why it never started, or an empty string.</summary>
    public required string Problem { get; init; }
}

/// <summary>
/// The folder of one job on the second PC. Through its files, the process that runs the test and the ones that answer for it
/// know about each other.
/// </summary>
/// <param name="folder">The folder.</param>
internal sealed class ThereJob(string folder)
{
    private readonly string running = Path.Combine(folder, "running");
    private readonly string task = Path.Combine(folder, "task.json");
    private readonly string result = Path.Combine(folder, "result.json");
    private readonly string asked = Path.Combine(folder, "asked");
    private readonly string stop = Path.Combine(folder, "stop");
    private readonly string memory = Path.Combine(folder, "memory");

    /// <summary>The file with its output.</summary>
    public string Output { get; } = Path.Combine(folder, "output.log");

    /// <summary>The file with its errors.</summary>
    public string Errors { get; } = Path.Combine(folder, "errors.log");

    /// <summary>Whether the process that runs the test is there.</summary>
    public bool IsRunning => ThereFolders.IsHeld(running);

    /// <summary>Whether the test is over.</summary>
    public bool IsDone => File.Exists(result);

    /// <summary>Whether the session wants it to stop.</summary>
    public bool MustStop => File.Exists(stop);

    /// <summary>How long ago the session last asked about it.</summary>
    public TimeSpan Silence => ThereFolders.Now - File.GetLastWriteTimeUtc(asked);

    /// <summary>The memory it used when that was last measured, in GB.</summary>
    public double Memory
    {
        get => double.TryParse(Read(memory), NumberStyles.Float, CultureInfo.InvariantCulture, out var used) ? used : 0;
        set => Write(memory, value.ToString("0.00", CultureInfo.InvariantCulture));
    }

    /// <summary>Makes the folder.</summary>
    /// <param name="what">What to run.</param>
    public void Make(ThereTask what)
    {
        Directory.CreateDirectory(folder);
        Write(task, JsonSerializer.Serialize(what));
        Ask();
    }

    /// <summary>Reads what to run.</summary>
    /// <returns>It.</returns>
    /// <exception cref="JsonException">When there is nothing in the file.</exception>
    public ThereTask Task() => JsonSerializer.Deserialize<ThereTask>(File.ReadAllText(task)) ?? throw new JsonException($"{task} is empty.");

    /// <summary>Shows that the process that runs the test is there.</summary>
    /// <returns>The hold. It ends with the process.</returns>
    public FileStream Hold() => ThereFolders.Hold(running);

    /// <summary>Takes note that the session asked about it.</summary>
    public void Ask() => Write(asked, string.Empty);

    /// <summary>Stops the test.</summary>
    public void Stop() => Write(stop, string.Empty);

    /// <summary>Writes how it ended.</summary>
    /// <param name="end">The end.</param>
    public void Finish(ThereResult end)
    {
        // In one go: who sees the file can read all of it.
        Write(result + ".new", JsonSerializer.Serialize(end));
        File.Move(result + ".new", result);
    }

    /// <summary>Reads how it ended.</summary>
    /// <returns>The end.</returns>
    /// <exception cref="JsonException">When there is nothing in the file.</exception>
    public ThereResult Result() => JsonSerializer.Deserialize<ThereResult>(File.ReadAllText(result)) ?? throw new JsonException($"{result} is empty.");

    /// <summary>Removes the folder: the session has everything.</summary>
    public void Forget()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The process that ran the test is still ending. It goes when the next test starts.
        }
    }

    private static string Read(string path)
    {
        try
        {
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return reader.ReadToEnd();
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }

    /// <summary>Writes a small file that others may be reading right now.</summary>
    private static void Write(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        stream.Write(System.Text.Encoding.UTF8.GetBytes(text));
        stream.Flush();
        File.SetLastWriteTimeUtc(stream.SafeFileHandle, ThereFolders.Now);
    }
}
