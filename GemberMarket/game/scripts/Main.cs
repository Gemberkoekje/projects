using GemberMarket.Presentation.Planning;
using GemberMarket.Presentation.World;
using Godot;

namespace GemberMarket.Presentation;

/// <summary>
/// The root of the main scene: opens the planning view (Track S) or the 3D world (Track W), as the command line says.
/// </summary>
public partial class Main : Node
{
    /// <inheritdoc />
    public override void _Ready()
    {
        var options = CommandLine.Parse(OS.GetCmdlineUserArgs());
        if (options.ShotsDir.Length > 0)
        {
            GetWindow().Size = new Vector2I(1920, 1080);
        }

        if (options.OpensWorld)
        {
            var world = GD.Load<PackedScene>("res://world/World.tscn").Instantiate<WorldRoot>();
            world.Options = options;
            AddChild(world);
        }
        else
        {
            var planning = GD.Load<PackedScene>("res://scenes/Planning.tscn").Instantiate<PlanningRoot>();
            planning.Options = options;
            AddChild(planning);
        }
    }
}
