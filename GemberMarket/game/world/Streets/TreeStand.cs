using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>Trees, collected one by one and then drawn many at a time: the trunks in one go and the crowns by their shape.</summary>
internal sealed class TreeStand
{
    // From further away than this nobody sees the trunks of a wood.
    private const float WoodTrunks = 330;

    private readonly List<Tree> trees = [];

    /// <summary>The trees so far.</summary>
    public IReadOnlyList<Tree> Trees => trees;

    /// <summary>Adds a tree.</summary>
    public void Add(Tree tree) => trees.Add(tree);

    /// <summary>A crown's green. The baked shade darkens a crown, so its colour is lifted to come out as the kit's.</summary>
    /// <param name="furniture">The kit's colours.</param>
    /// <param name="random">The tree's own random stream.</param>
    /// <param name="accentChance">The chance that it is in blossom, or on the turn.</param>
    public static Color Green(FurnitureRules furniture, StableRandom random, double accentChance)
    {
        ArgumentNullException.ThrowIfNull(furniture);
        ArgumentNullException.ThrowIfNull(random);
        return Palette.Shade(Palette.Parse(random.Pick(random.Chance(accentChance) ? furniture.TreeAccents : furniture.TreeGreens)), random.Range(1.12, 1.38));
    }

    /// <summary>The green of an evergreen.</summary>
    /// <param name="furniture">The kit's colours.</param>
    /// <param name="random">The tree's own random stream.</param>
    public static Color Evergreen(FurnitureRules furniture, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(furniture);
        ArgumentNullException.ThrowIfNull(random);
        return Palette.Shade(Palette.Parse(furniture.Conifer), random.Range(1.2, 1.5));
    }

    /// <summary>Draws the trees under <paramref name="parent"/>.</summary>
    /// <param name="parent">The node to add to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="trunk">The trunks' colour.</param>
    /// <param name="side">The side of the squares they are drawn in, in metres; smaller where many stand together, as each square is as detailed as its nearest tree needs.</param>
    public void Build(Node3D parent, WorldMaterials materials, Color trunk, float side = Scatter.Square)
    {
        ArgumentNullException.ThrowIfNull(materials);
        var trunks = new[] { new List<Transform3D>(), new List<Transform3D>() };
        var crowns = Enumerable.Range(0, 2 * (TreeMeshes.Crowns + 1)).Select(_ => (Places: new List<Transform3D>(), Greens: new List<Color>())).ToArray();
        foreach (var tree in trees)
        {
            var trunkRadius = 0.13f + (0.012f * tree.Height);
            var (places, greens) = crowns[tree.Shape + (tree.Deep ? TreeMeshes.Crowns + 1 : 0)];
            var conifer = tree.Shape == TreeMeshes.Crowns;

            // A broad crown is a little taller than wide and hangs low; an evergreen nearly reaches the ground.
            var halfHeight = conifer ? (tree.Height - 1.1f) / 2 : Math.Min(tree.Crown * 1.12f, tree.Height * 0.55f);
            var crownCentre = tree.Height - halfHeight;
            var trunkTop = conifer ? 2.2f : crownCentre;
            trunks[tree.Deep ? 1 : 0].Add(new Transform3D(Basis.FromScale(new Vector3(trunkRadius * 2, trunkTop, trunkRadius * 2)), Polygons.To3(tree.At, tree.Ground)));
            var spread = conifer ? tree.Crown * 0.92f : tree.Crown * 1.08f;
            var turn = new Basis(Vector3.Up, tree.Turn) * Basis.FromScale(new Vector3(spread, halfHeight, spread));
            places.Add(new Transform3D(turn, Polygons.To3(tree.At, tree.Ground + crownCentre)));
            greens.Add(tree.Green);
        }

        var wood = TreeMeshes.Trunk(trunk);
        Scatter.Add(parent, "Tree trunks", wood, materials.Opaque, trunks[0], [], 0, side);
        Scatter.Add(parent, "Tree trunks in woods", wood, materials.Opaque, trunks[1], [], WoodTrunks, side);
        for (var i = 0; i < crowns.Length; i++)
        {
            var (deep, shape) = (i > TreeMeshes.Crowns, i % (TreeMeshes.Crowns + 1));
            if (crowns[i].Places.Count > 0)
            {
                Scatter.Add(parent, $"Tree crowns {shape}{(deep ? " in woods" : "")}", deep ? TreeMeshes.WoodCrown(shape) : TreeMeshes.Crown(shape), materials.Foliage, crowns[i].Places, crowns[i].Greens, side);
            }
        }
    }
}
