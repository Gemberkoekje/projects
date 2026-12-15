using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The few materials every generated mesh shares (game/world/materials/). Colour comes from vertex colours,
/// so a whole lot row or the whole street network is one mesh per material.
/// </summary>
internal sealed class WorldMaterials
{
    private WorldMaterials(Material opaque, Material glass, Material water, Material foliage)
    {
        Opaque = opaque;
        Glass = glass;
        Water = water;
        Foliage = foliage;
    }

    /// <summary>Matte surfaces: walls, roofs, paving, trims.</summary>
    public Material Opaque { get; }

    /// <summary>Windows: dark and a little glossy, so they catch the sky.</summary>
    public Material Glass { get; }

    /// <summary>Canals and the moat.</summary>
    public Material Water { get; }

    /// <summary>Tree crowns.</summary>
    public Material Foliage { get; }

    /// <summary>Loads the materials from res://world/materials/.</summary>
    public static WorldMaterials Load() => new(
        GD.Load<Material>("res://world/materials/opaque.tres"),
        GD.Load<Material>("res://world/materials/glass.tres"),
        GD.Load<Material>("res://world/materials/water.tres"),
        GD.Load<Material>("res://world/materials/foliage.tres"));
}
