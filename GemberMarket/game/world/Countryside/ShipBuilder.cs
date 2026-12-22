using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// What sails on the rivers: inland barges of about 90 m with their wheelhouse at the back, and motor cutters of 9 m.
/// The origin of each is its middle at the water line, its bow towards +X.
/// </summary>
internal static class ShipBuilder
{
    private static readonly Color[] Hulls = [new(0.13f, 0.20f, 0.17f), new(0.15f, 0.19f, 0.27f), new(0.33f, 0.12f, 0.11f)];
    private static readonly Color White = new(0.93f, 0.92f, 0.88f);
    private static readonly Color Deck = new(0.47f, 0.49f, 0.47f);
    private static readonly Color Glass = new(0.17f, 0.22f, 0.25f);

    /// <summary>Builds a ship and has it sail.</summary>
    /// <param name="parent">The node to add it to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="rule">The ship.</param>
    /// <param name="level">The height of the water.</param>
    /// <param name="index">Which of the ships it is; gives its colours.</param>
    /// <param name="moving">The moving scenery.</param>
    public static void Build(Node3D parent, WorldMaterials materials, BoatRule rule, float level, int index, MovingScenery moving)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(moving);
        var line = new Polyline(Landscape.ToPoints(rule.Line));
        var round = line.Start.DistanceTo(line.End) < 1;
        var ship = new Node3D { Name = $"Ship {index + 1}" };
        parent.AddChild(ship);
        var mesh = new MeshBuilder();
        var barge = rule.Kind == BoatKind.Barge;
        if (barge)
        {
            Barge(mesh, Hulls[index % Hulls.Length], StableRandom.For("barge", index));
        }
        else
        {
            Cutter(mesh);
        }

        Neighbourhood.AddMesh(ship, "Hull", [(mesh, materials.Opaque)], true);

        // It looks from where its stern was to where its bow will be, so it turns as slowly as a ship does.
        var reach = barge ? 32f : 5f;
        moving.Add(time =>
        {
            var at = (float)Mathf.PosMod(rule.At + (rule.Speed * (time - rule.Time)), line.Length);
            Vector2 Point(float along) => line.PointAt(round ? Mathf.PosMod(along, line.Length) : Math.Clamp(along, 0, line.Length));
            var way = (Point(at + reach) - Point(at - reach)).Normalized();
            ship.Transform = RailwayBuilder.Facing(Polygons.To3(way), Polygons.To3(line.PointAt(at), level));
        });
    }

    // Outlines across a hull: a flat bottom under the water, the side, and the bulwark.
    private static Vector3[] Section(float x, float half, float deck) =>
        [new(x, deck, -half), new(x, 0.5f, -half), new(x, -0.6f, -half * 0.92f), new(x, -0.6f, half * 0.92f), new(x, 0.5f, half), new(x, deck, half)];

    private static void Hull(MeshBuilder mesh, (float X, float Half, float Deck)[] sections, Color hull, Color band, Color deck)
    {
        var rings = sections.Select(s => Section(s.X, s.Half, s.Deck)).ToList();
        EarthWorks.Loft(mesh, rings, (_, face) => face is 0 or 4 ? band : hull, false);
        for (var i = 0; i + 1 < rings.Count; i++)
        {
            var sunk = Vector3.Down * 0.12f;
            mesh.Quad(rings[i][0] + sunk, rings[i + 1][0] + sunk, rings[i + 1][5] + sunk, rings[i][5] + sunk, deck, Vector3.Up);
        }

        mesh.Quad(rings[0][0], rings[0][2], rings[0][3], rings[0][5], hull, Vector3.Left);
    }

    private static void Barge(MeshBuilder mesh, Color hull, StableRandom random)
    {
        const float half = 5.2f;
        Hull(
            mesh,
            [(-46, half * 0.72f, 1.7f), (-44, half * 0.94f, 1.6f), (-38, half, 1.25f), (33, half, 1.25f), (38, half * 0.95f, 1.6f), (42, half * 0.74f, 2.2f), (44.6f, half * 0.40f, 2.7f), (46, 0.25f, 2.9f)],
            hull,
            Palette.Shade(hull, 1.35f),
            Deck);

        // The hold's coaming with its hatches, in sections.
        var hatch = random.Chance(0.5) ? new Color(0.72f, 0.72f, 0.66f) : new Color(0.55f, 0.62f, 0.60f);
        mesh.Box(new Vector3(-0.5f, 1.65f, 0), new Vector3(32.5f, 0, 0), Vector3.Up * 0.55f, new Vector3(0, 0, 4.2f), Palette.Shade(hull, 1.25f));
        for (var i = 0; i < 13; i++)
        {
            mesh.Box(new Vector3(-30.5f + (i * 5), 2.38f + (i % 2 * 0.06f), 0), new Vector3(2.42f, 0, 0), Vector3.Up * 0.2f, new Vector3(0, 0, 4.35f), Palette.Shade(hatch, random.Range(0.95, 1.05)), 0.08f);
        }

        // The house at the back, and the wheelhouse on it, lowered to fit under the bridges.
        mesh.Box(new Vector3(-39.6f, 2.05f, 0), new Vector3(3.8f, 0, 0), Vector3.Up * 0.75f, new Vector3(0, 0, 4.0f), White, 0.06f);
        mesh.Box(new Vector3(-37.6f, 3.35f, 0), new Vector3(1.6f, 0, 0), Vector3.Up * 0.95f, new Vector3(0, 0, 2.3f), White, 0.06f);
        mesh.Box(new Vector3(-37.6f, 3.72f, 0), new Vector3(1.64f, 0, 0), Vector3.Up * 0.42f, new Vector3(0, 0, 2.34f), Glass);
        mesh.Box(new Vector3(-37.5f, 4.36f, 0), new Vector3(1.95f, 0, 0), Vector3.Up * 0.08f, new Vector3(0, 0, 2.65f), Palette.Shade(White, 0.95f), 0.03f);
        foreach (var side in new[] { -1f, 1f })
        {
            for (var i = 0; i < 4; i++)
            {
                mesh.Box(new Vector3(-42.3f + (i * 1.8f), 2.2f, side * 4.01f), new Vector3(0.55f, 0, 0), Vector3.Up * 0.28f, new Vector3(0, 0, 0.03f), Glass);
            }
        }

        mesh.Bar(new Vector3(40.5f, 2.2f, 0), new Vector3(40.5f, 4.4f, 0), 0.07f, White);

        // The skipper's car stands on deck behind the house.
        mesh.Box(new Vector3(-43.9f, 2.0f, 0.3f), new Vector3(0.85f, 0, 0), Vector3.Up * 0.32f, new Vector3(0, 0, 2.0f), new Color(0.55f, 0.14f, 0.12f), 0.12f);
        mesh.Box(new Vector3(-43.9f, 2.5f, 0.15f), new Vector3(0.72f, 0, 0), Vector3.Up * 0.24f, new Vector3(0, 0, 1.15f), Glass, 0.12f);
        mesh.Box(new Vector3(42.2f, 2.6f, 0), new Vector3(0.7f, 0, 0), Vector3.Up * 0.35f, new Vector3(0, 0, 0.9f), Deck, 0.08f);
    }

    private static void Cutter(MeshBuilder mesh)
    {
        const float half = 1.5f;
        Hull(
            mesh,
            [(-4.4f, half * 0.80f, 0.85f), (-3.0f, half * 0.96f, 0.82f), (1.0f, half, 0.90f), (3.0f, half * 0.68f, 1.05f), (4.1f, half * 0.28f, 1.18f), (4.5f, 0.08f, 1.24f)],
            new Color(0.90f, 0.89f, 0.84f),
            new Color(0.16f, 0.24f, 0.40f),
            new Color(0.60f, 0.45f, 0.29f));
        mesh.Box(new Vector3(0.9f, 1.18f, 0), new Vector3(1.55f, 0, 0), Vector3.Up * 0.38f, new Vector3(0, 0, 1.02f), White, 0.08f);
        mesh.Box(new Vector3(0.9f, 1.26f, 0), new Vector3(1.3f, 0, 0), Vector3.Up * 0.15f, new Vector3(0, 0, 1.04f), Glass);
        mesh.Box(new Vector3(-1.1f, 1.45f, 0), new Vector3(0.6f, 0, 0), Vector3.Up * 0.65f, new Vector3(0, 0, 0.95f), White, 0.05f);
        mesh.Box(new Vector3(-1.1f, 1.72f, 0), new Vector3(0.62f, 0, 0), Vector3.Up * 0.24f, new Vector3(0, 0, 0.97f), Glass);
        mesh.Box(new Vector3(-1.2f, 2.14f, 0), new Vector3(0.9f, 0, 0), Vector3.Up * 0.05f, new Vector3(0, 0, 1.1f), new Color(0.60f, 0.45f, 0.29f), 0.02f);
        mesh.Box(new Vector3(-3.4f, 0.98f, 0), new Vector3(0.45f, 0, 0), Vector3.Up * 0.2f, new Vector3(0, 0, 1.0f), new Color(0.60f, 0.45f, 0.29f), 0.04f);

        // The skipper at the tiller, simplified to what is seen from the bank.
        mesh.Box(new Vector3(-2.4f, 1.45f, 0.3f), new Vector3(0.14f, 0, 0), Vector3.Up * 0.42f, new Vector3(0, 0, 0.22f), new Color(0.62f, 0.20f, 0.16f), 0.06f);
        mesh.Box(new Vector3(-2.4f, 2.0f, 0.3f), new Vector3(0.11f, 0, 0), Vector3.Up * 0.13f, new Vector3(0, 0, 0.1f), new Color(0.87f, 0.68f, 0.56f), 0.05f);
    }
}
