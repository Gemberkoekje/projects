using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>
/// The roll cage's loads (tools/blender/roll_cage.py), by node name: both are in the model, and one or neither
/// is shown.
/// </summary>
internal static class RollCageRig
{
    /// <summary>Cartons and trays of ambient lines.</summary>
    public const string Ambient = "LoadAmbient";

    /// <summary>Crates of milk and yoghurt.</summary>
    public const string Chilled = "LoadChilled";

    /// <summary>Whether a model is a roll cage, i.e. has both loads.</summary>
    public static bool IsRollCage(Node3D model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.FindChild(Ambient, true, false) is Node3D && model.FindChild(Chilled, true, false) is Node3D;
    }

    /// <summary>Shows the cage's load: one of the two, or neither for an empty cage.</summary>
    /// <exception cref="ArgumentException">The load is <see cref="CargoLoad.None"/>.</exception>
    public static void SetLoad(Node3D cage, CargoLoad load)
    {
        ArgumentNullException.ThrowIfNull(cage);
        if (load == CargoLoad.None)
        {
            throw new ArgumentException("A roll cage's load must be empty, ambient or chilled.", nameof(load));
        }

        if (cage.FindChild(Ambient, true, false) is Node3D ambient)
        {
            ambient.Visible = load == CargoLoad.Ambient;
        }

        if (cage.FindChild(Chilled, true, false) is Node3D chilled)
        {
            chilled.Visible = load == CargoLoad.Chilled;
        }
    }
}
