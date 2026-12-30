using System.Globalization;
using System.Text.RegularExpressions;

namespace GpuStick.Core.Line;

/// <summary>What was typed after "gpu run".</summary>
public sealed partial record RunRequest
{
    /// <summary>How to use it.</summary>
    public const string Usage = """
        gpu run --who <session> --why <reason> --for <time> [--share <percent>] [--memory <GB>]
                [--exclusive gpu | memory | both] [--wait | --user-ok]
                [--anywhere [--with <file or folder>] [--env <name>]] -- <command>
        gpu status
        gpu watch

        gpu run starts the command when there is room for it: on the GPU, and in the memory of the PC. It gives them back
        when the command ends.
          --who      your session or project, such as Vista
          --why      what it is for, such as "Reference render"
          --for      how long you expect it to take: 40m, 2h or 1h30m
                     Be honest: a short job can go ahead of longer ones, and the others then count on your estimate
          --share    let other sessions run next to it: the part of the GPU it needs, in usage or in GPU memory,
                     whichever is more, such as 40. Sessions share the GPU up to 95% together.
                     Leave it out to have the GPU to yourself, or when you don't know. 0 is for a test that needs a lot
                     of memory but no GPU
          --memory   the memory of the PC it needs in GB, all its programs together, such as 5. Say it from 2 GB up.
                     When the job ends, gpu tells you the most it used: use that the next time
          --exclusive  nobody else may use the same next to it:
                     gpu     the GPU to yourself, as without --share. Tests that need only memory may run next to it
                     memory  no other test that needs memory. Also say --share: 0 for no GPU
                     both    no other job at all, for a performance test
          --anywhere  it may run on the second PC, when it is done sooner there. For a test with --share 0 and --memory. You see
                     its output and get its exit code, but files it writes stay there. The current folder goes along, without
                     what git ignores, and JAVA_HOME becomes the same version there
          --with     with --anywhere: a file or folder outside the current one, or one that git ignores, that it needs
          --env      with --anywhere: a variable it needs. JAVA_TOOL_OPTIONS, JAVA_OPTS and GRADLE_OPTS always go along
          --wait     you have asked the user: stay in line until they let it run
          --user-ok  the user said yes in the chat

        If there is no room, it waits in line and starts by itself, so run it in the background.
        Exit code 75 means that the user has the GPU, or that their own programs use the memory: ask them when to proceed.
        Any other exit code is that of the command.

        gpu watch is for a hook of Claude Code, not for you. It ends with exit code 2 when a job of the session takes much
        longer than --for, which wakes the session.
        """;

    /// <summary>The session or project.</summary>
    public required string Who { get; init; }

    /// <summary>What it is for.</summary>
    public required string Why { get; init; }

    /// <summary>How long it should take.</summary>
    public required TimeSpan Estimate { get; init; }

    /// <summary>How much of the GPU it needs, in percent. 0 when it doesn't use the GPU.</summary>
    public required int Share { get; init; }

    /// <summary>How much of the PC's memory it needs, in GB. 0 when it doesn't say.</summary>
    public required double Memory { get; init; }

    /// <summary>Whether no other job that needs memory may run next to it.</summary>
    public required bool IsMemoryExclusive { get; init; }

    /// <summary>What to do when the user has the GPU.</summary>
    public required RunMode Mode { get; init; }

    /// <summary>Whether it may run on the second PC.</summary>
    public bool IsAnywhere { get; init; }

    /// <summary>The files and folders it needs there on top of the current folder.</summary>
    public IReadOnlyList<string> With { get; init; } = [];

    /// <summary>The names of the variables it needs there on top of the usual ones.</summary>
    public IReadOnlyList<string> Variables { get; init; } = [];

    /// <summary>The program to run and its arguments.</summary>
    public required IReadOnlyList<string> Command { get; init; }

    /// <summary>Reads the arguments after "run".</summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The request, or messages that say what is wrong.</returns>
    public static Result<RunRequest> Parse(IReadOnlyList<string> args)
    {
        var (who, why, time, exclusive) = (string.Empty, string.Empty, string.Empty, string.Empty);
        var shares = new List<int>();
        var memory = 0d;
        var modes = new HashSet<RunMode>();
        var isAnywhere = false;
        var (with, variables) = (new List<string>(), new List<string>());
        var problems = new List<string>();
        var place = 0;
        for (; place < args.Count && args[place] != "--"; place++)
        {
            switch (args[place])
            {
                case "--who": who = Value(); break;
                case "--why": why = Value(); break;
                case "--for": time = Value(); break;
                case "--share": shares.Add(Percent(Value())); break;
                case "--memory": memory = Gigabytes(Value()); break;
                case "--exclusive": exclusive = Value() is { Length: > 0 } what ? what.ToLowerInvariant() : "?"; break;
                case "--wait": modes.Add(RunMode.Wait); break;
                case "--user-ok": modes.Add(RunMode.UserOk); break;
                case "--anywhere": isAnywhere = true; break;
                case "--with": with.Add(Value()); break;
                case "--env": variables.Add(Value()); break;
                default: problems.Add($"Unknown option {args[place]}. Put -- before the command."); break;
            }
        }

        string[] command = [.. args.Skip(place + 1)];
        var estimate = Time(time);
        Need(who.Length > 0, "--who is missing: your session or project.");
        Need(why.Length > 0, "--why is missing: what it is for.");
        Need(estimate > TimeSpan.Zero, "--for is missing or not a time: use something like 40m, 2h or 1h30m.");
        problems.AddRange(Needs(shares, memory, exclusive));
        Need(modes.Count < 2, "Use --wait or --user-ok, not both.");
        problems.AddRange(Luggage(isAnywhere, isForMemoryOnly: memory > 0 && shares.LastOrDefault(GpuLine.Everything) == 0 && exclusive.Length == 0, with, variables));
        Need(command.Length > 0, "There is no command. Put it after --.");

        return problems.Count > 0
            ? Result.WithMessages<RunRequest>(problems.Select(p => ValidationMessage.Error(p)))
            : Result.For(new RunRequest { Who = who, Why = why, Estimate = estimate, Share = shares.LastOrDefault(GpuLine.Everything), Memory = memory, IsMemoryExclusive = exclusive is "memory" or "both", Mode = modes.FirstOrDefault(RunMode.Ask), IsAnywhere = isAnywhere, With = with, Variables = variables, Command = command });

        string Value() => place + 1 < args.Count && args[place + 1] != "--" ? args[++place].Trim() : string.Empty;

        void Need(bool ok, string problem)
        {
            if (!ok)
            {
                problems.Add(problem);
            }
        }
    }

    /// <summary>Tells what is wrong with what it needs of the GPU and of the memory.</summary>
    private static IEnumerable<string> Needs(List<int> shares, double memory, string exclusive)
    {
        if (shares.Exists(s => s is < 0 or > GpuLine.MostShared))
        {
            yield return $"--share must be a number from 0 to {GpuLine.MostShared}. Leave it out to have the GPU to yourself.";
        }

        if (memory < 0)
        {
            yield return "--memory must be a number of GB, such as 5 or 2.5.";
        }

        switch (exclusive)
        {
            case "" when memory == 0 && shares.Contains(0):
                yield return "--share 0 means that it doesn't use the GPU. Say with --memory how much memory it needs.";
                break;

            case "gpu" or "both" when shares.Count > 0:
                yield return "--share lets others use the GPU too. Leave it out with --exclusive gpu or both.";
                break;

            case "memory" when shares.Count == 0:
                yield return "With --exclusive memory, say with --share how much of the GPU it needs: 0 for none. If it needs the GPU to itself too, use --exclusive both.";
                break;

            case "" or "gpu" or "memory" or "both":
                break;

            default:
                yield return "--exclusive must be gpu, memory or both.";
                break;
        }
    }

    /// <summary>Tells what is wrong with what it says about the second PC.</summary>
    private static IEnumerable<string> Luggage(bool isAnywhere, bool isForMemoryOnly, List<string> with, List<string> variables)
    {
        if (isAnywhere && !isForMemoryOnly)
        {
            yield return "--anywhere is for a test without GPU work: use it with --share 0 and --memory, and without --exclusive.";
        }

        if (!isAnywhere && with.Count + variables.Count > 0)
        {
            yield return "--with and --env are for a test on the second PC: use them with --anywhere.";
        }

        if (with.Contains(string.Empty))
        {
            yield return "--with needs a file or folder.";
        }

        if (variables.Contains(string.Empty))
        {
            yield return "--env needs the name of a variable.";
        }
    }

    /// <summary>Reads a share. "100" isn't one: a job that wants everything leaves it out. Gives -1 when it makes no sense.</summary>
    private static int Percent(string text)
        => int.TryParse(text.TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var percent) && percent != GpuLine.Everything ? percent : -1;

    /// <summary>Reads an amount of memory. Gives -1 when it makes no sense.</summary>
    private static double Gigabytes(string text)
    {
        var match = MemoryPattern().Match(text);
        return match.Success && double.TryParse(match.Groups["n"].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var gigabytes) && gigabytes > 0 ? gigabytes : -1;
    }

    private static TimeSpan Time(string text)
    {
        var match = TimePattern().Match(text);
        return match.Success
            ? TimeSpan.FromMinutes((60 * Number(match.Groups["h"])) + Number(match.Groups["m"]))
            : TimeSpan.Zero;

        static int Number(Group group) => int.TryParse(group.Value, out var number) ? number : 0;
    }

    [GeneratedRegex("^((?<h>[0-9]{1,3})h)?((?<m>[0-9]{1,4})(m|min)?)?$", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex TimePattern();

    [GeneratedRegex("^(?<n>[0-9]{1,4}([.][0-9]{1,3})?) ?(g|gb)?$", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex MemoryPattern();
}
