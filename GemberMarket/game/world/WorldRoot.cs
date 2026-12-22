using GemberMarket.Core.Content;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The root of the 3D world (Track W). It loads a map through Core and has the world build it as a village, a town
/// (the region's Centrum) or a city, as game/world/sizes.json says; the demo's buttons switch between them. In
/// screenshot mode it writes one PNG per view of one size, then quits.
/// </summary>
public partial class WorldRoot : Node3D
{
    // Frames to wait before the first screenshot, so shadows and SSAO have settled, and after each camera move.
    private const int FramesBeforeFirstShot = 10;
    private const int FramesPerShot = 4;
    private int frames;
    private int shot;
    private bool failed;
    private SizeList sizes = new() { Default = "", Sizes = [] };
    private int wanted = -1;
    private int waited;

    /// <summary>The command line, set before the world enters the tree.</summary>
    public CommandLine Options { get; set; } = CommandLine.Parse([]);

    private Neighbourhood World => GetNode<Neighbourhood>("Centrum");

    private DemoBar Bar => GetNode<DemoBar>("DemoBar");

    /// <inheritdoc />
    public override void _Ready()
    {
        try
        {
            sizes = KitLoader.LoadSizes(new GodotContentSource("res://world/"));
            var size = sizes.Find(Options.Size);
            Build(size);
            if (Options.ShotsDir.Length > 0)
            {
                Neighbourhood.HoldStill();
                return;
            }

            var bar = new DemoBar { Name = "DemoBar" };
            AddChild(bar);
            bar.OfferSizes(sizes.Sizes, Choose);
            OfferViews(sizes.Sizes.TakeWhile(s => s != size).Count());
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

    private void Build(SizeRule size)
    {
        var map = MapLoader.Load(new GodotContentSource(size.From == SizeMap.Game ? "res://content/" : "res://world/"), size.Map);
        GD.Print($"GemberMarket: map '{map.Id}' has {map.NodeCount} nodes, {map.SegmentCount} segments and {map.File.Sites.Count} site(s).");
        World.Build(map, size);
    }

    // Building takes a few seconds, so say so first and build once that is on screen.
    private void Choose(int index)
    {
        wanted = index;
        waited = 0;
        Bar.Say($"Building the {sizes.Sizes[index].Name.ToLowerInvariant()}…");
    }

    private void BuildWanted()
    {
        if (wanted < 0 || ++waited < 3)
        {
            return;
        }

        var index = wanted;
        wanted = -1;
        try
        {
            Build(sizes.Sizes[index]);
            OfferViews(index);
        }
        catch (Exception ex) when (ex is ContentLoadException or InvalidDataException)
        {
            GD.PushError(ex.Message);
            Bar.Say("That didn't work; the reason is in the log.");
        }
    }

    private void OfferViews(int size) => Bar.OfferViews(size, World.Views, view => World.Show(World.Views[view]));

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Options.ShotsDir.Length == 0 || failed)
        {
            BuildWanted();
            return;
        }

        frames++;
        if (shot >= World.Views.Count || frames < (shot == 0 ? FramesBeforeFirstShot : FramesPerShot))
        {
            if (World.Views.Count == 0)
            {
                GD.PushError("GemberMarket: screenshot mode found no views.");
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
