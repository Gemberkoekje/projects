using GemberMarket.Core.Content;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The root of the 3D world (Track W). It loads the region through Core and has the world build the Centrum
/// neighbourhood. In screenshot mode it writes one PNG per view in game/world/shots.json, then quits.
/// </summary>
public partial class WorldRoot : Node3D
{
    // Frames to wait before the first screenshot, so shadows and SSAO have settled, and after each camera move.
    private const int FramesBeforeFirstShot = 10;
    private const int FramesPerShot = 4;
    private int frames;
    private int shot;
    private bool failed;

    /// <summary>The command line, set before the world enters the tree.</summary>
    public CommandLine Options { get; set; } = CommandLine.Parse([]);

    private Neighbourhood World => GetNode<Neighbourhood>("Centrum");

    /// <inheritdoc />
    public override void _Ready()
    {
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
            if (Options.ShotsDir.Length > 0)
            {
                GetTree().Quit(1);
            }
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Options.ShotsDir.Length == 0 || failed)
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
        var folder = OutputPaths.Resolve(Options.ShotsDir);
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
}
