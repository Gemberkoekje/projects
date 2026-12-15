using Godot;

namespace GemberMarket.Presentation;

/// <summary>Where output folders given on the command line point.</summary>
public static class OutputPaths
{
    /// <summary>
    /// Godot runs inside game/ when started with --path, so a relative folder such as out/shots is taken from the
    /// GemberMarket folder above it, where the commands in CLAUDE.md run.
    /// </summary>
    /// <param name="path">A relative or absolute folder, or a res:// or user:// path.</param>
    /// <returns>The absolute folder.</returns>
    public static string Resolve(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.StartsWith("res://", StringComparison.Ordinal) || path.StartsWith("user://", StringComparison.Ordinal))
        {
            return ProjectSettings.GlobalizePath(path);
        }

        return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", path));
    }
}
