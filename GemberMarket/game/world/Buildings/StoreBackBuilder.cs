using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// The back of a store that takes its goods in there: a roller door under a small canopy with the room behind it, a
/// door for the staff, and at a loading area the docks for trucks, some with a trailer at them.
/// </summary>
internal static class StoreBackBuilder
{
    // A dock's floor is as high as a trailer's.
    private const float DockHeight = 1.15f;
    private const float DockHalf = 1.45f;
    private const float DockTop = 4.1f;
    private const float Slat = 0.18f;

    private static readonly Color Steel = new(0.72f, 0.73f, 0.72f);
    private static readonly Color DarkSteel = new(0.30f, 0.32f, 0.34f);
    private static readonly Color Rubber = new(0.10f, 0.10f, 0.11f);
    private static readonly Color Concrete = new(0.66f, 0.65f, 0.62f);
    private static readonly Color Inside = new(0.80f, 0.80f, 0.77f);
    private static readonly Color Floor = new(0.52f, 0.53f, 0.54f);
    private static readonly Color Light = new(1.0f, 0.97f, 0.88f);
    private static readonly Color Warning = new(0.93f, 0.76f, 0.18f);

    /// <summary>Adds the fixed parts to the lot's meshes.</summary>
    public static void Build(MeshBuilder opaque, MeshBuilder glass, StoreBackPlan plan, BrandRules brand)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(brand);
        var green = Palette.Parse(brand.Green);
        var orange = Palette.Parse(brand.Orange);
        var frame = plan.Frame;

        // Paint and steel, whatever the wall round it is made of.
        using var plain = opaque.On(SurfaceKind.None);
        Room(opaque, frame, plan.DoorMiddle);
        DoorSurround(opaque, frame, plan.DoorMiddle, green, orange);

        // The staff's door, on the side with the most wall.
        var staff = plan.StaffDoor;
        Openings.Door(opaque, glass, frame, staff, 0, 1.0f, 2.15f, green, Steel);
        opaque.Box(frame, staff - 0.14f, staff + 0.14f, 2.75f, 2.87f, 0, 0.22f, Light, 0.02f);

        var docks = plan.Docks.ToList();
        for (var i = 0; i < docks.Count; i++)
        {
            Dock(opaque, frame, docks[i], green);
            if (i % 2 == 1)
            {
                Trailer(opaque, frame, docks[i], green, orange);
            }
        }

        // A concrete foot along the wall, against the wheels; not in front of the doors.
        var gaps = new[] { (From: plan.DoorMiddle - (StoreBackPlan.DoorWidth / 2) - 0.2f, To: plan.DoorMiddle + (StoreBackPlan.DoorWidth / 2) + 0.2f), (From: staff - 0.65f, To: staff + 0.65f) };
        using (opaque.On(SurfaceKind.Stone))
        {
            var start = 0.05f;
            foreach (var (from, to) in gaps.OrderBy(g => g.From).Append((plan.Width - 0.05f, plan.Width)))
            {
                opaque.Box(frame, start, from, 0, 0.35f, 0, 0.07f, Concrete);
                start = to;
            }
        }
    }

    /// <summary>Hangs the roller door in its doorway, shut.</summary>
    /// <param name="parent">The node to add it to.</param>
    /// <param name="plan">The store's back.</param>
    /// <param name="material">The buildings' material.</param>
    /// <returns>The door.</returns>
    public static RollerDoor Door(Node3D parent, StoreBackPlan plan, Material material)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(plan);
        var slats = new MeshBuilder();
        var frame = new FacadeFrame(Vector3.Zero, Vector3.Right, Vector3.Back);
        const float half = StoreBackPlan.DoorWidth / 2;
        var count = (int)Math.Ceiling(StoreBackPlan.DoorHeight / Slat);
        for (var i = 0; i < count; i++)
        {
            var top = -i * Slat;
            var bottom = Math.Max(-StoreBackPlan.DoorHeight, top - Slat);
            slats.Box(frame, -half, half, bottom + 0.012f, top, -0.10f, -0.05f, i == count - 1 ? DarkSteel : Palette.Shade(Steel, i % 2 == 0 ? 1.04f : 0.98f), 0.012f);
            slats.Panel(frame, -half, half, bottom, bottom + 0.012f, -0.09f, DarkSteel);
        }

        var mesh = new ArrayMesh();
        slats.CommitTo(mesh, material);
        var at = plan.Frame.At(plan.DoorMiddle, 0);
        var curtain = new Node3D
        {
            Name = $"Roller door {plan.LotId}",
            Transform = new Transform3D(new Basis(plan.Frame.U, Vector3.Up, plan.Frame.N), at + (Vector3.Up * StoreBackPlan.DoorHeight)),
        };
        curtain.AddChild(new MeshInstance3D { Mesh = mesh });

        // The door rolls up by its height; the node round it keeps its place and direction.
        var holder = new Node3D { Name = $"Back door {plan.LotId}", Transform = curtain.Transform };
        curtain.Transform = Transform3D.Identity;
        holder.AddChild(curtain);
        parent.AddChild(holder);
        return new RollerDoor(at, plan.Frame.N, curtain);
    }

    // What can be seen through the open door: a pale room, lit, with a protective rail along its walls.
    private static void Room(MeshBuilder mesh, FacadeFrame frame, float middle)
    {
        const float height = 3.2f;
        const float half = StoreBackPlan.RoomHalf;
        const float depth = StoreBackPlan.RoomDepth;
        var (left, right) = (middle - half, middle + half);
        Vector3 At(float u, float v, float n) => frame.At(u, v, -n);
        mesh.Quad(At(left, 0.035f, 0), At(right, 0.035f, 0), At(right, 0.035f, depth), At(left, 0.035f, depth), Floor, Vector3.Up);
        mesh.Quad(At(left, height, 0), At(right, height, 0), At(right, height, depth), At(left, height, depth), Inside, Vector3.Down);
        mesh.Quad(At(left, 0, depth), At(right, 0, depth), At(right, height, depth), At(left, height, depth), Inside, frame.N);
        mesh.Quad(At(left, 0, 0), At(left, 0, depth), At(left, height, depth), At(left, height, 0), Palette.Shade(Inside, 0.92f), frame.U);
        mesh.Quad(At(right, 0, 0), At(right, 0, depth), At(right, height, depth), At(right, height, 0), Palette.Shade(Inside, 0.92f), -frame.U);
        mesh.Box(frame, left, right, 0.75f, 0.95f, -depth, -depth + 0.06f, Warning);
        for (var u = left + 1.2f; u < right - 0.6f; u += 2.4f)
        {
            mesh.Box(frame, u - 0.08f, u + 0.08f, height - 0.09f, height - 0.02f, -depth + 0.6f, -0.8f, Light);
        }
    }

    // A steel frame with the box the door rolls into, a canopy over it with a lamp, and posts that keep vehicles off.
    private static void DoorSurround(MeshBuilder mesh, FacadeFrame frame, float middle, Color green, Color orange)
    {
        const float half = StoreBackPlan.DoorWidth / 2;
        const float top = StoreBackPlan.DoorHeight;
        mesh.Box(frame, middle - half - 0.16f, middle - half, 0, top, -0.12f, 0.08f, DarkSteel, 0.02f);
        mesh.Box(frame, middle + half, middle + half + 0.16f, 0, top, -0.12f, 0.08f, DarkSteel, 0.02f);
        mesh.Box(frame, middle - half - 0.16f, middle + half + 0.16f, top, top + 0.42f, -0.02f, 0.2f, green, 0.04f);
        mesh.Box(frame, middle - 2.3f, middle + 2.3f, 3.42f, 3.56f, 0, 1.5f, green, 0.03f);
        mesh.Box(frame, middle - 2.31f, middle + 2.31f, 3.44f, 3.52f, 1.46f, 1.53f, orange);
        mesh.Box(frame, middle - 0.5f, middle + 0.5f, 3.36f, 3.42f, 0.5f, 0.7f, Light);
        foreach (var side in new[] { -1, 1 })
        {
            var u = middle + (side * 2.15f);
            mesh.Bar(frame.At(u, 4.15f, 0.02f), frame.At(u, 3.55f, 1.35f), 0.03f, DarkSteel);
            var post = middle + (side * (half + 0.42f));
            mesh.Box(frame, post - 0.09f, post + 0.09f, 0, 1.0f, 0.35f, 0.53f, Warning, 0.03f);
            mesh.Box(frame, post - 0.095f, post + 0.095f, 0.55f, 0.72f, 0.345f, 0.535f, Rubber);
        }
    }

    // One dock: a sectional door at the height of a trailer's floor, in a cushioned black surround, with rubber
    // buffers under it and lines on the ground that lead a truck in.
    private static void Dock(MeshBuilder mesh, FacadeFrame frame, float u, Color green)
    {
        mesh.Box(frame, u - DockHalf - 0.35f, u + DockHalf + 0.35f, 0, DockHeight, 0, 0.16f, Concrete, 0.02f);
        for (var i = 0; i < 5; i++)
        {
            var bottom = DockHeight + (i * (DockTop - DockHeight) / 5);
            mesh.Box(frame, u - DockHalf, u + DockHalf, bottom + 0.015f, bottom + ((DockTop - DockHeight) / 5), 0, 0.06f, new Color(0.90f, 0.90f, 0.87f), 0.015f);
        }

        mesh.Box(frame, u - 0.9f, u + 0.9f, DockHeight + 1.95f, DockHeight + 2.2f, 0.05f, 0.075f, new Color(0.22f, 0.28f, 0.33f));
        mesh.Box(frame, u - DockHalf - 0.4f, u - DockHalf, DockHeight - 0.1f, DockTop + 0.1f, 0, 0.6f, Rubber, 0.06f);
        mesh.Box(frame, u + DockHalf, u + DockHalf + 0.4f, DockHeight - 0.1f, DockTop + 0.1f, 0, 0.6f, Rubber, 0.06f);
        mesh.Box(frame, u - DockHalf - 0.4f, u + DockHalf + 0.4f, DockTop, DockTop + 0.55f, 0, 0.65f, Rubber, 0.06f);
        mesh.Box(frame, u - DockHalf - 0.4f, u + DockHalf + 0.4f, DockTop + 0.55f, DockTop + 0.72f, 0, 0.7f, green, 0.03f);
        foreach (var side in new[] { -1, 1 })
        {
            var at = u + (side * 0.95f);
            mesh.Box(frame, at - 0.13f, at + 0.13f, 0.6f, DockHeight - 0.02f, 0.14f, 0.32f, Rubber, 0.03f);
            var line = u + (side * (DockHalf + 0.25f));
            mesh.Quad(frame.At(line - 0.07f, 0.032f, 0.8f), frame.At(line + 0.07f, 0.032f, 0.8f), frame.At(line + 0.07f, 0.032f, 15), frame.At(line - 0.07f, 0.032f, 15), Warning, Vector3.Up);
        }
    }

    // A trailer left at its dock: a white box on three axles, resting on its front legs.
    private static void Trailer(MeshBuilder mesh, FacadeFrame frame, float u, Color green, Color orange)
    {
        const float half = 1.26f;
        const float back = 0.62f;
        const float length = 13.4f;
        const float floor = DockHeight - 0.05f;
        var white = new Color(0.93f, 0.93f, 0.91f);
        mesh.Box(frame, u - half, u + half, floor, 3.95f, back, back + length, white, 0.04f);
        foreach (var side in new[] { -1, 1 })
        {
            // The brand's stripes along both sides, and the rail under them.
            var (from, to) = side < 0 ? (u - half - 0.012f, u - half) : (u + half, u + half + 0.012f);
            mesh.Box(frame, from, to, 1.75f, 2.75f, back + 0.4f, back + length - 0.4f, green);
            mesh.Box(frame, from, to, 1.55f, 1.70f, back + 0.4f, back + length - 0.4f, orange);
            var rail = u + (side * (half - 0.05f));
            mesh.Box(frame, rail - 0.03f, rail + 0.03f, 0.55f, 0.95f, back + 5.4f, back + 10.2f, DarkSteel);
            var leg = u + (side * 0.95f);
            mesh.Box(frame, leg - 0.07f, leg + 0.07f, 0, floor, back + length - 2.6f, back + length - 2.45f, DarkSteel);
            for (var axle = 0; axle < 3; axle++)
            {
                Wheel(mesh, frame, u + (side * 1.02f), back + 1.9f + (axle * 1.32f));
            }
        }

        mesh.Box(frame, u - 0.5f, u + 0.5f, 0.75f, floor, back + 0.6f, back + length - 0.8f, DarkSteel);
        mesh.Box(frame, u - 1.1f, u + 1.1f, 2.0f, 3.1f, back + length, back + length + 0.35f, new Color(0.80f, 0.81f, 0.80f), 0.05f);
    }

    private static void Wheel(MeshBuilder mesh, FacadeFrame frame, float u, float n)
    {
        const float radius = 0.5f;
        var across = new FacadeFrame(frame.At(u, radius, n), frame.N, frame.U);
        var tyre = Enumerable.Range(0, 18).Select(i => Vector2.FromAngle(i * Mathf.Tau / 18) * radius).ToArray();
        var hub = tyre.Select(p => p * 0.55f).ToArray();
        mesh.Extrude(across, tyre, -0.2f, 0.2f, Rubber);
        mesh.Extrude(across, hub, -0.22f, 0.22f, Steel);
    }
}
