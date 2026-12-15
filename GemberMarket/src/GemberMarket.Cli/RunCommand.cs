using System.Globalization;
using GemberMarket.Core.Bots;
using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Review;

namespace GemberMarket.Cli;

/// <summary>
/// <c>run</c> (BUILD_BRIEF §8.6): plays a scenario headless with a bot and writes a Markdown report per day, listing every
/// failure with its cause chain, and the whole event log to <c>out/run-&lt;scenario&gt;-&lt;seed&gt;/</c>.
/// </summary>
internal static class RunCommand
{
    public const string Usage =
        "gembermarket run <scenario> [--seed <n>] [--bot naive]\n"
        + "    plays the scenario headless with a bot and writes out/run-<scenario>-<seed>/day-<n>.md, each failure with its cause chain,\n    and events.log";

    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        if (args.Count == 0 || args[0].StartsWith("--", StringComparison.Ordinal) || args.Count % 2 != 1)
        {
            return Fail(error, "run needs a scenario, then --seed and --bot if wanted.");
        }

        var scenarioId = args[0];
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 1; i + 1 < args.Count; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(args[i][2..], args[i + 1]))
            {
                return Fail(error, $"Can't read '{args[i]}'.");
            }
        }

        var unknown = options.Keys.Except(["seed", "bot"]).ToList();
        if (unknown.Count > 0)
        {
            return Fail(error, $"Unknown option --{unknown[0]}.");
        }

        var seedText = options.GetValueOrDefault("seed", "1");
        if (!ulong.TryParse(seedText, NumberStyles.None, CultureInfo.InvariantCulture, out var seed))
        {
            return Fail(error, $"--seed takes a whole number, not '{seedText}'.");
        }

        var bot = options.GetValueOrDefault("bot", NaiveBot.Name);
        if (bot != NaiveBot.Name)
        {
            return Fail(error, $"The only bot so far is '{NaiveBot.Name}'; the others come in S4.");
        }

        var content = GameContentLoader.Load(new DirectoryContentSource(RepoLocator.ContentFolder));
        if (content.Scenarios.All(s => s.Id != scenarioId))
        {
            return Fail(error, $"There is no scenario '{scenarioId}'; there are {string.Join(", ", content.Scenarios.Select(s => s.Id))}.");
        }

        var session = GameSession.Start(content, scenarioId, seed);
        var refused = NaiveBot.Play(session);
        var folder = Path.Combine(RepoLocator.OutFolder, string.Create(CultureInfo.InvariantCulture, $"run-{scenarioId}-{seed}"));
        Directory.CreateDirectory(folder);
        foreach (var review in session.Reviews)
        {
            var weekday = (Weekday)((((int)session.Scenario.StartsOn - 1 + review.Day) % 7) + 1);
            var path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"day-{review.Day + 1}.md"));
            File.WriteAllText(path, DayReport.ToMarkdown(review, session.Scenario.Name, weekday.ToString()));
            output.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"Day {review.Day + 1} ({weekday}): balance € {review.ClosingBalance:0.00}, slots {review.SlotsHit} hit / {review.SlotsMissed} missed, {review.Failures.Count} failures → {path}"));
        }

        File.WriteAllLines(Path.Combine(folder, "events.log"), session.Events.Select(e => e.ToLogLine()));
        foreach (var rejection in refused)
        {
            output.WriteLine($"The bot was refused: {rejection.Text}");
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{session.Events.Count} events, {session.Causes.Count} causes, log hash {session.LogHash()[..16]}"));
        return 0;
    }

    private static int Fail(TextWriter error, string message)
    {
        error.WriteLine(message);
        error.WriteLine("Usage: " + Usage);
        return 2;
    }
}
