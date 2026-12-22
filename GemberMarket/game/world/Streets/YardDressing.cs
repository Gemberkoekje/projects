using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// What stands along the back wall of a store beside its roller door: containers for paper and waste, pallets, crates
/// and empty roll cages; and the hatched ground in front of the door that has to stay clear.
/// </summary>
internal static class YardDressing
{
    private const float DoorClear = 2.9f;
    private const float DockClear = 2.4f;
    private const float Row = 0.95f;

    private static readonly Color Wood = new(0.72f, 0.57f, 0.38f);
    private static readonly Color Dark = new(0.16f, 0.17f, 0.18f);
    private static readonly Color Line = new(0.90f, 0.78f, 0.28f);
    private static readonly Color[] Containers = [new(0.16f, 0.36f, 0.62f), new(0.30f, 0.32f, 0.33f), new(0.20f, 0.42f, 0.26f)];
    private static readonly Color[] Crates = [new(0.18f, 0.42f, 0.28f), new(0.20f, 0.36f, 0.58f), new(0.62f, 0.20f, 0.18f)];

    /// <summary>Dresses the yards behind the stores.</summary>
    /// <param name="parent">The node to add to.</param>
    /// <param name="backs">The stores' backs.</param>
    /// <param name="yards">The outlines of the map's yards.</param>
    /// <param name="models">The models, for the roll cages.</param>
    /// <param name="material">The structures' material.</param>
    public static void Build(Node3D parent, IEnumerable<StoreBackPlan> backs, IReadOnlyList<Vector2[]> yards, ModelLibrary models, Material material)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(backs);
        ArgumentNullException.ThrowIfNull(yards);
        ArgumentNullException.ThrowIfNull(models);
        var mesh = new MeshBuilder();
        foreach (var back in backs)
        {
            var random = StableRandom.For(back.LotId, 0, "yard");
            Hatch(mesh, back);
            var u = 0.8f;
            for (var i = random.Between(0, 3); u < back.Width - 0.8f; i++)
            {
                var kind = i % 4;
                var width = kind switch { 0 => 1.5f, 1 => 1.35f, 2 => 2.6f, _ => 0.8f };
                var middle = u + (width / 2);
                var at = back.Frame.At(middle, 0, Row);
                var free = Math.Abs(middle - back.DoorMiddle) > DoorClear + (width / 2)
                    && back.Docks.All(d => Math.Abs(middle - d) > DockClear + (width / 2))
                    && Math.Abs(middle - back.StaffDoor) > 0.8f + (width / 2)
                    && yards.Any(y => Polygons.Contains(y, new Vector2(at.X, at.Z)));
                if (!free)
                {
                    u += 0.6f;
                    i--;
                    continue;
                }

                switch (kind)
                {
                    case 0:
                        Container(mesh, back.Frame, middle, random.Pick(Containers));
                        break;
                    case 1:
                        Pallets(mesh, back.Frame, middle, random.Between(3, 9), random);
                        break;
                    case 2:
                        Cages(parent, back, middle, models);
                        break;
                    default:
                        Stack(mesh, back.Frame, middle, random);
                        break;
                }

                u += width + random.Range(0.25, 1.3);
            }
        }

        Neighbourhood.AddMesh(parent, "Store yards", [(mesh, material)], true);
    }

    // Slanting lines in front of the door: keep clear.
    private static void Hatch(MeshBuilder mesh, StoreBackPlan back)
    {
        const float half = 1.7f;
        const float deep = 2.6f;
        const float y = 0.031f;
        var frame = back.Frame;
        var middle = back.DoorMiddle;
        void Stroke(Vector2 a, Vector2 b)
        {
            var side = (b - a).Normalized();
            side = new Vector2(-side.Y, side.X) * 0.05f;
            mesh.Quad(frame.At(a.X - side.X, y, a.Y - side.Y), frame.At(b.X - side.X, y, b.Y - side.Y), frame.At(b.X + side.X, y, b.Y + side.Y), frame.At(a.X + side.X, y, a.Y + side.Y), Line, Vector3.Up);
        }

        var (left, right) = (middle - half, middle + half);
        Stroke(new(left, 0.2f), new(left, deep));
        Stroke(new(right, 0.2f), new(right, deep));
        Stroke(new(left, deep), new(right, deep));
        for (var s = 0.6f; s < (2 * half) + deep - 0.4f; s += 0.75f)
        {
            // The line u - left + n - 0.2 = s, where it is inside the box.
            var from = new Vector2(left + Math.Max(0, s - (deep - 0.2f)), 0.2f + Math.Min(s, deep - 0.2f));
            var to = new Vector2(left + Math.Min(s, 2 * half), 0.2f + Math.Max(0, s - (2 * half)));
            Stroke(from, to);
        }
    }

    // A waste container on small wheels, its lid sloping to the front.
    private static void Container(MeshBuilder mesh, FacadeFrame frame, float u, Color colour)
    {
        mesh.Box(frame, u - 0.68f, u + 0.68f, 0.18f, 1.12f, Row - 0.5f, Row + 0.5f, colour, 0.05f);
        mesh.Box(frame, u - 0.72f, u + 0.72f, 1.12f, 1.24f, Row - 0.54f, Row + 0.54f, Palette.Shade(colour, 0.78f), 0.05f);
        mesh.Box(frame, u - 0.76f, u + 0.76f, 0.92f, 1.0f, Row - 0.05f, Row + 0.05f, Dark);
        foreach (var side in new[] { -1, 1 })
        {
            foreach (var end in new[] { -1, 1 })
            {
                mesh.Box(frame.At(u + (side * 0.55f), 0.1f, Row + (end * 0.38f)), frame.U * 0.04f, Vector3.Up * 0.09f, frame.N * 0.09f, Dark, 0.02f);
            }
        }
    }

    private static void Pallets(MeshBuilder mesh, FacadeFrame frame, float u, int count, StableRandom random)
    {
        using var kind = mesh.On(SurfaceKind.Wood);
        for (var i = 0; i < count; i++)
        {
            var bottom = 0.03f + (i * 0.145f);
            var shift = random.Range(-0.04, 0.04);
            var colour = Palette.Shade(Wood, random.Range(0.82, 1.08));
            foreach (var block in new[] { -0.36f, 0, 0.36f })
            {
                mesh.Box(frame, u - 0.6f + shift, u + 0.6f + shift, bottom, bottom + 0.1f, Row + block - 0.05f, Row + block + 0.05f, Palette.Shade(colour, 0.8f));
            }

            mesh.Box(frame, u - 0.6f + shift, u + 0.6f + shift, bottom + 0.1f, bottom + 0.14f, Row - 0.4f, Row + 0.4f, colour);
        }
    }

    private static void Stack(MeshBuilder mesh, FacadeFrame frame, float u, StableRandom random)
    {
        var colour = random.Pick(Crates);
        for (var i = random.Between(4, 8); i > 0; i--)
        {
            mesh.Box(frame, u - 0.3f, u + 0.3f, 0.03f + ((i - 1) * 0.2f), 0.02f + (i * 0.2f), Row - 0.2f, Row + 0.2f, Palette.Shade(colour, random.Range(0.94, 1.06)), 0.02f);
        }
    }

    // Three empty roll cages, waiting to go back.
    private static void Cages(Node3D parent, StoreBackPlan back, float u, ModelLibrary models)
    {
        for (var i = 0; i < 3; i++)
        {
            var cage = models.Instance("roll-cage");
            RollCageRig.SetLoad(cage, CargoLoad.Empty);
            var at = back.Frame.At(u + ((i - 1) * 0.86f), Layers.Pavement, Row);
            var holder = new Node3D { Name = $"Empty cage {i + 1} {back.LotId}", Transform = new Transform3D(Basis.LookingAt(back.Frame.N, Vector3.Up, true), at) };
            holder.AddChild(cage);
            parent.AddChild(holder);
        }
    }
}
