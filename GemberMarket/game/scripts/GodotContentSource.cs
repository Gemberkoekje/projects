using GemberMarket.Core.Content;
using Godot;

namespace GemberMarket.Presentation;

/// <summary>Reads content through Godot's file access, so it works from res:// in the editor and in exports.</summary>
public sealed class GodotContentSource : IContentSource
{
    private readonly string root;

    /// <summary>Reads content below a res:// folder.</summary>
    /// <param name="root">The folder, ending in a slash, e.g. "res://content/".</param>
    public GodotContentSource(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        this.root = root;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ListJsonFiles(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        using var directory = DirAccess.Open(root + folder);
        if (directory is null)
        {
            return [];
        }

        return directory.GetFiles()
            .Where(name => name.EndsWith(".json", StringComparison.Ordinal))
            .Select(name => folder.Length == 0 ? name : $"{folder}/{name}")
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <inheritdoc />
    public bool Exists(string relativePath) => Godot.FileAccess.FileExists(root + relativePath);

    /// <inheritdoc />
    public string ReadText(string relativePath) => Godot.FileAccess.GetFileAsString(root + relativePath);
}
