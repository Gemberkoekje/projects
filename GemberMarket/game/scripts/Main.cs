using GemberMarket.Core.Content;
using GemberMarket.Presentation.World;
using Godot;

namespace GemberMarket.Presentation;

/// <summary>
/// The root of the main scene. It loads the region through Core and has the world build the Centrum
/// neighbourhood (W1). In screenshot mode it writes one PNG per view in game/world/shots.json, then quits.
/// </summary>
public partial class Main : Node3D
{
    // Frames to wait before the first screenshot, so shadows and SSAO have settled, and after each camera move.
    private const int FramesBeforeFirstShot = 10;
    private const int FramesPerShot = 4;
    private CommandLine options = CommandLine.Parse([]);
    private int frames;
    private int shot;
    private bool failed;

    private Neighbourhood World => GetNode<Neighbourhood>("Centrum");

    /// <inheritdoc />
    public override void _Ready()
    {
        options = CommandLine.Parse(OS.GetCmdlineUserArgs());
        if (options.ShotsDir.Length > 0)
        {
            GetWindow().Size = new Vector2I(1920, 1080);
        }

        try
        {
            var map = MapLoader.Load(new GodotContentSource("res://content/"), "region");
            GD.Print($"GemberMarket: map '{map.Id}' has {map.NodeCount} nodes, {map.SegmentCount} segments and {map.File.Sites.Count} site(s).");
            World.Build(map);
        }
        catch (Exception ex) when (ex is ContentLoadException or InvalidDataException)
        {
            GD.PushError(ex.Message);
            failed = true;
            if (options.ShotsDir.Length > 0)
            {
                GetTree().Quit(1);
            }
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (options.ShotsDir.Length == 0 || failed)
        {
            return;
        }

        frames++;
        if (shot >= World.Views.Count || frames < (shot == 0 ? FramesBeforeFirstShot : FramesPerShot))
        {
            if (World.Views.Count == 0)
            {
                GD.PushError("GemberMarket: screenshot mode found no views in game/world/shots.json.");
                GetTree().Quit(1);
            }

            return;
        }

        var view = World.Views[shot];
        var folder = ResolveOutput(options.ShotsDir);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, view.Id + ".png");
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"GemberMarket: screenshot {path} ({error}).");
        if (error != Error.Ok)
        {
            GetTree().Quit(1);
            return;
        }

        frames = 0;
        if (++shot < World.Views.Count)
        {
            World.Show(World.Views[shot]);
        }
        else
        {
            GetTree().Quit(0);
        }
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
