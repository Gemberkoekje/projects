using System.Globalization;
using System.Text.RegularExpressions;

namespace GpuStick.Core.Line;

/// <summary>What was typed after "gpu run".</summary>
public sealed partial record RunRequest
{
    /// <summary>How to use it.</summary>
    public const string Usage = """
        gpu run --who <session> --why <reason> --for <time> [--share <percent>] [--wait | --user-ok] -- <command>
        gpu status

        gpu run starts the command when the GPU is free, and gives the GPU back when it ends.
          --who      your session or project, such as Vista
          --why      what it is for, such as "Reference render"
          --for      how long you expect it to take: 40m, 2h or 1h30m
          --share    let other sessions run next to it: the part of the GPU it needs, in usage or in memory,
                     whichever is more, such as 40. Sessions share the GPU up to 95% together.
                     Leave it out to have the GPU to yourself, for a performance test or when you don't know
          --wait     you have asked the user: stay in line until they let it run
          --user-ok  the user said yes in the chat

        If there is no room, it waits in line and starts by itself, so run it in the background.
        Exit code 75 means that the user has the GPU: ask them when to proceed.
        Any other exit code is that of the command.
        """;

    /// <summary>The session or project.</summary>
    public required string Who { get; init; }

    /// <summary>What it is for.</summary>
    public required string Why { get; init; }

    /// <summary>How long it should take.</summary>
    public required TimeSpan Estimate { get; init; }

    /// <summary>How much of the GPU it needs, in percent.</summary>
    public required int Share { get; init; }

    /// <summary>What to do when the user has the GPU.</summary>
    public required RunMode Mode { get; init; }

    /// <summary>The program to run and its arguments.</summary>
    public required IReadOnlyList<string> Command { get; init; }

    /// <summary>Reads the arguments after "run".</summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The request, or messages that say what is wrong.</returns>
    public static Result<RunRequest> Parse(IReadOnlyList<string> args)
    {
        var (who, why, time) = (string.Empty, string.Empty, string.Empty);
        var share = GpuLine.Everything;
        var modes = new HashSet<RunMode>();
        var problems = new List<string>();
        var place = 0;
        for (; place < args.Count && args[place] != "--"; place++)
        {
            switch (args[place])
            {
                case "--who": who = Value(); break;
                case "--why": why = Value(); break;
                case "--for": time = Value(); break;
                case "--share": share = Percent(Value()); break;
                case "--wait": modes.Add(RunMode.Wait); break;
                case "--user-ok": modes.Add(RunMode.UserOk); break;
                default: problems.Add($"Unknown option {args[place]}. Put -- before the command."); break;
            }
        }

        string[] command = [.. args.Skip(place + 1)];
        var estimate = Time(time);
        Need(who.Length > 0, "--who is missing: your session or project.");
        Need(why.Length > 0, "--why is missing: what it is for.");
        Need(estimate > TimeSpan.Zero, "--for is missing or not a time: use something like 40m, 2h or 1h30m.");
        Need(share is (> 0 and <= GpuLine.MostShared) or GpuLine.Everything, $"--share must be a number from 1 to {GpuLine.MostShared}. Leave it out to have the GPU to yourself.");
        Need(modes.Count < 2, "Use --wait or --user-ok, not both.");
        Need(command.Length > 0, "There is no command. Put it after --.");

        return problems.Count > 0
            ? Result.WithMessages<RunRequest>(problems.Select(p => ValidationMessage.Error(p)))
            : Result.For(new RunRequest { Who = who, Why = why, Estimate = estimate, Share = share, Mode = modes.FirstOrDefault(RunMode.Ask), Command = command });

        string Value() => place + 1 < args.Count && args[place + 1] != "--" ? args[++place].Trim() : string.Empty;

        void Need(bool ok, string problem)
        {
            if (!ok)
            {
                problems.Add(problem);
            }
        }
    }

    private static int Percent(string text)
        => int.TryParse(text.TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var percent) && percent != GpuLine.Everything ? percent : 0;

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
}
