using GpuStick.Core.Line;

namespace GpuStick.Core.Second;

/// <summary>A file that goes to the second PC.</summary>
/// <param name="Path">Its path from the folder it belongs to.</param>
/// <param name="Size">Its size in bytes.</param>
/// <param name="Time">When it was last written, in ticks. The copy gets the same time, so it shows whether it is still the same.</param>
public readonly record struct SentFile(string Path, long Size, long Time);

/// <summary>Files that go along together: the project, or what one --with names.</summary>
public sealed record Bundle
{
    /// <summary>The name of the file or folder that --with names. Empty for the project itself.</summary>
    public required string Name { get; init; }

    /// <summary>The files. For --with, their paths start with the name.</summary>
    public required IReadOnlyList<SentFile> Files { get; init; }
}

/// <summary>The first thing that gpu here says to gpu there: what is coming.</summary>
public sealed record ThereHello
{
    /// <summary>The job.</summary>
    public required JobId Job { get; init; }

    /// <summary>A name for the project, that is also good for a folder. Copies of the same repository have the same one.</summary>
    public required string Project { get; init; }

    /// <summary>The main version of the Java it needs, or 0.</summary>
    public required int Java { get; init; }

    /// <summary>The project, and after that everything of --with.</summary>
    public required IReadOnlyList<Bundle> Bundles { get; init; }
}

/// <summary>The answer to <see cref="ThereHello" />.</summary>
public sealed record ThereWelcome
{
    /// <summary>Why it can't run there, or an empty string.</summary>
    public string Problem { get; init; } = string.Empty;

    /// <summary>Where each of the bundles is there.</summary>
    public IReadOnlyList<string> Places { get; init; } = [];

    /// <summary>The files it doesn't have yet: their numbers, counted through all bundles.</summary>
    public IReadOnlyList<int> Needed { get; init; } = [];

    /// <summary>The folder of the Java, or an empty string.</summary>
    public string JavaHome { get; init; } = string.Empty;
}

/// <summary>
/// What to run there. The needed files follow it, each one as a line with its size and then its contents.
/// </summary>
public sealed record ThereStart
{
    /// <summary>The program and its arguments, with the paths of the second PC.</summary>
    public required IReadOnlyList<string> Command { get; init; }

    /// <summary>The variables it needs.</summary>
    public required IReadOnlyDictionary<string, string> Variables { get; init; }

    /// <summary>Whether its output and its errors go to the same place, as with 2>&amp;1. They then stay in the right order.</summary>
    public required bool IsMerged { get; init; }
}

/// <summary>
/// How it goes there. One comes every two seconds at least, so gpu here knows that the connection still works.
/// </summary>
public sealed record ThereNews
{
    /// <summary>New output.</summary>
    public ReadOnlyMemory<byte> Output { get; init; }

    /// <summary>New output of errors.</summary>
    public ReadOnlyMemory<byte> Errors { get; init; }

    /// <summary>The memory it uses now, in GB.</summary>
    public double Memory { get; init; }

    /// <summary>Whether the command has ended. All its output is then sent.</summary>
    public bool IsDone { get; init; }

    /// <summary>The exit code of the command, when it is done.</summary>
    public int ExitCode { get; init; }

    /// <summary>The most memory it used, in GB, when it is done.</summary>
    public double MostMemory { get; init; }

    /// <summary>Why it doesn't run there, or an empty string.</summary>
    public string Problem { get; init; } = string.Empty;
}

/// <summary>The words that go over the connection, apart from the messages.</summary>
public static class ThereWords
{
    /// <summary>What the command prompt there says when that PC doesn't have this version of gpu yet.</summary>
    public const string Missing = "missing";

    /// <summary>The session is still there.</summary>
    public const string StillHere = ".";

    /// <summary>The session wants the test to stop.</summary>
    public const string Stop = "stop";

    /// <summary>All news has arrived: the output can go.</summary>
    public const string GotAll = "got all";
}
