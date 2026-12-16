using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The few materials every generated mesh shares (game/world/materials/). Colour comes from vertex colours,
/// so a whole lot row or the whole street network is one mesh per material; the opaque scenery's finish rides in
/// the colour's alpha (Geometry/FinishTag.cs). The shaders sample the noise <see cref="SceneryTextures"/> makes.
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

    /// <summary>The opaque scenery: walls, roofs, paving, ground, trims, each drawn by its finish.</summary>
    public Material Opaque { get; }

    /// <summary>Windows: dark and a little glossy, so they catch the sky.</summary>
    public Material Glass { get; }

    /// <summary>Canals and the moat, as poured resin.</summary>
    public Material Water { get; }

    /// <summary>Tree crowns, as clump foam.</summary>
    public Material Foliage { get; }

    /// <summary>Loads the materials from res://world/materials/ and gives the shaders their noise.</summary>
    public static WorldMaterials Load()
    {
        var materials = new WorldMaterials(
            GD.Load<Material>("res://world/materials/opaque.tres"),
            GD.Load<Material>("res://world/materials/glass.tres"),
            GD.Load<Material>("res://world/materials/water.tres"),
            GD.Load<Material>("res://world/materials/foliage.tres"));
        foreach (var material in new[] { materials.Opaque, materials.Water, materials.Foliage }.OfType<ShaderMaterial>())
        {
            material.SetShaderParameter("grain", SceneryTextures.Grain);
            material.SetShaderParameter("cells", SceneryTextures.Cells);
        }

        return materials;
    }
}
