namespace GemberMarket.Presentation;

/// <summary>
/// The user arguments after <c>--</c> on Godot's command line (BUILD_BRIEF §8.6). M0 knows <c>--shots</c>;
/// later milestones add <c>--scenario</c>, <c>--seed</c>, <c>--clicktest</c>, <c>--autoplay</c> and <c>--feed</c>.
/// </summary>
public sealed class CommandLine
{
    /// <summary>Where screenshot mode writes its PNGs, relative to the GemberMarket folder; empty when not in screenshot mode.</summary>
    public string ShotsDir { get; private set; } = "";

    /// <summary>Parses the arguments; unknown ones are ignored.</summary>
    /// <param name="args">The arguments after <c>--</c>.</param>
    /// <returns>The parsed options.</returns>
    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var line = new CommandLine();
        for (var i = 0; i < args.Count; i++)
        {
            var next = i + 1 < args.Count ? args[i + 1] : "";
            if (args[i] == "--shots" && next.Length > 0)
            {
                line.ShotsDir = next;
                i++;
            }
        }

        return line;
    }
}
