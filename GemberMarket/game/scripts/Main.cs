using GemberMarket.Core.Content;
using Godot;

namespace GemberMarket.Presentation;

/// <summary>
/// The root of the main scene. In M0 it loads the region through Core, to prove the Godot project runs
/// Core, and shows an empty 3D scene: ground, a low sun and the street camera's angle from the design canvas.
/// </summary>
public partial class Main : Node3D
{
    // Frames to wait before a screenshot, so shadows and SSAO have settled.
    private const int FramesBeforeShot = 10;
    private CommandLine options = CommandLine.Parse([]);
    private int frames;

    /// <inheritdoc />
    public override void _Ready()
    {
        options = CommandLine.Parse(OS.GetCmdlineUserArgs());
        try
        {
            var map = MapLoader.Load(new GodotContentSource("res://content/"), "region");
            GD.Print($"GemberMarket: map '{map.Id}' has {map.NodeCount} nodes, {map.SegmentCount} segments and {map.File.Sites.Count} site(s).");
        }
        catch (ContentLoadException ex)
        {
            GD.PushError(ex.Message);
            if (options.ShotsDir.Length > 0)
            {
                GetTree().Quit(1);
            }
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (options.ShotsDir.Length == 0 || ++frames != FramesBeforeShot)
        {
            return;
        }

        var folder = ResolveOutput(options.ShotsDir);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "main.png");
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"GemberMarket: screenshot {path} ({error}).");
        GetTree().Quit(error == Error.Ok ? 0 : 1);
    }

    // Godot runs inside game/ when started with --path, so a relative folder such as out/shots is taken
    // from the GemberMarket folder above it, where the commands in CLAUDE.md run.
    private static string ResolveOutput(string path)
    {
        if (path.StartsWith("res://", StringComparison.Ordinal) || path.StartsWith("user://", StringComparison.Ordinal))
        {
            return ProjectSettings.GlobalizePath(path);
        }

        return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", path));
    }
}
