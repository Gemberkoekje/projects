using System.Globalization;

namespace GemberMarket.Presentation;

/// <summary>
/// The user arguments after <c>--</c> on Godot's command line (BUILD_BRIEF §8.6). Without arguments the game opens the
/// planning view on Baseline. <c>--scenario</c> and <c>--seed</c> choose the scenario; <c>--world</c> or
/// <c>--feed &lt;id&gt;</c> open the 3D world instead, <c>--size</c> as a village, a town or a city; <c>--film &lt;id&gt;</c>
/// plays a film there; <c>--shots &lt;dir&gt;</c> writes screenshots of whichever opens (the world's when no scenario is
/// given) and quits. Later milestones add <c>--clicktest</c> and <c>--autoplay</c>.
/// </summary>
public sealed class CommandLine
{
    /// <summary>Every argument after <c>--</c>, for options a part of the game reads itself.</summary>
    public IReadOnlyList<string> Args { get; private set; } = [];

    /// <summary>Where screenshot mode writes its PNGs, relative to the GemberMarket folder; empty when not in screenshot mode.</summary>
    public string ShotsDir { get; private set; } = "";

    /// <summary>The scenario to plan; empty when none was asked for.</summary>
    public string Scenario { get; private set; } = "";

    /// <summary>The world seed.</summary>
    public ulong Seed { get; private set; } = 1;

    /// <summary>The scripted feed the world plays (Track W); empty when none.</summary>
    public string Feed { get; private set; } = "";

    /// <summary>The film the world plays, an id in world/films/ (Track W); empty when none.</summary>
    public string Film { get; private set; } = "";

    /// <summary>True when <c>--world</c> was given.</summary>
    public bool World { get; private set; }

    /// <summary>The size of place the world shows, an id in world/sizes.json; empty for the default.</summary>
    public string Size { get; private set; } = "";

    /// <summary>True when the 3D world opens rather than the planning view.</summary>
    public bool OpensWorld => World || Feed.Length > 0 || Film.Length > 0 || Size.Length > 0 || (ShotsDir.Length > 0 && Scenario.Length == 0);

    /// <summary>Parses the arguments; unknown ones are ignored.</summary>
    /// <param name="args">The arguments after <c>--</c>.</param>
    /// <returns>The parsed options.</returns>
    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var line = new CommandLine { Args = args.ToArray() };
        for (var i = 0; i < args.Count; i++)
        {
            var next = i + 1 < args.Count ? args[i + 1] : "";
            var hasValue = next.Length > 0 && !next.StartsWith("--", StringComparison.Ordinal);
            switch (args[i])
            {
                case "--shots" when hasValue:
                    line.ShotsDir = next;
                    i++;
                    break;
                case "--scenario" when hasValue:
                    line.Scenario = next;
                    i++;
                    break;
                case "--seed" when hasValue && ulong.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var seed):
                    line.Seed = seed;
                    i++;
                    break;
                case "--feed" when hasValue:
                    line.Feed = next;
                    i++;
                    break;
                case "--film" when hasValue:
                    line.Film = next;
                    i++;
                    break;
                case "--size" when hasValue:
                    line.Size = next;
                    i++;
                    break;
                case "--world":
                    line.World = true;
                    break;
            }
        }

        return line;
    }
}
