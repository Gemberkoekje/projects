using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// The kit's parts that go in a facade: windows with frames, glazing bars and sills, doors with fanlights,
/// stoops, shop fronts with fascias and awnings, and bay windows.
/// Every part is placed in a facade frame (u along, v up, n out of the wall).
/// </summary>
internal static class Openings
{
    private const float Bar = 0.09f;
    private const float Proud = 0.07f;

    /// <summary>What lies behind a pane, for the glass shader.</summary>
    internal enum PaneKind
    {
        /// <summary>Not chosen; drawn as <see cref="Plain"/>.</summary>
        None = 0,

        /// <summary>A home: curtains, blinds, now and then a lamp.</summary>
        Home,

        /// <summary>A shop window with goods.</summary>
        Shop,

        /// <summary>Plain dark glass.</summary>
        Plain,
    }

    /// <summary>The glass shader's parameters for a pane: two random shares, and the kind in blue.</summary>
    public static Color PaneColour(PaneKind kind, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var blue = kind switch
        {
            PaneKind.Home => 0f,
            PaneKind.Shop => 0.5f,
            _ => 1f,
        };
        return new Color(random.Range(0, 1), random.Range(0, 1), blue);
    }

    /// <summary>A pane of glass, u0 to u1 and v0 to v1 at depth n.</summary>
    public static void Pane(MeshBuilder glass, FacadeFrame frame, float u0, float u1, float v0, float v1, float n, PaneKind kind, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(glass);
        glass.Pane(frame, u0, u1, v0, v1, n, PaneColour(kind, random));
    }

    /// <summary>A window centred at u with its bottom at v; glazing bars when <paramref name="bars"/>.</summary>
    public static void Window(MeshBuilder opaque, MeshBuilder glass, FacadeFrame frame, float u, float v, float width, float height, Color trim, bool bars, bool sill = true)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        var left = u - (width / 2);
        var right = u + (width / 2);
        Pane(glass, frame, left, right, v, v + height, 0.025f, PaneKind.Home, Seed(frame, u, v));
        opaque.Box(frame, left - Bar, left, v - 0.02f, v + height + Bar, 0, Proud, trim);
        opaque.Box(frame, right, right + Bar, v - 0.02f, v + height + Bar, 0, Proud, trim);
        opaque.Box(frame, left, right, v + height, v + height + Bar, 0, Proud, trim);
        if (bars)
        {
            opaque.Box(frame, u - 0.03f, u + 0.03f, v, v + height, 0.02f, 0.05f, trim);
            opaque.Box(frame, left, right, v + (height * 0.58f) - 0.03f, v + (height * 0.58f) + 0.03f, 0.02f, 0.05f, trim);
        }

        if (sill)
        {
            opaque.Box(frame, left - 0.15f, right + 0.15f, v - 0.11f, v + 0.01f, 0, 0.14f, Palette.Shade(trim, 0.9f));
        }
        else
        {
            opaque.Box(frame, left - Bar, right + Bar, v - Bar, v, 0, Proud, trim);
        }
    }

    /// <summary>Shutters on both sides of a window.</summary>
    public static void Shutters(MeshBuilder opaque, FacadeFrame frame, float u, float v, float width, float height, Color colour)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        var leaf = width / 2;
        foreach (var side in new[] { -1f, 1f })
        {
            var inner = u + (side * ((width / 2) + Bar + 0.02f));
            var outer = inner + (side * leaf);
            opaque.Box(frame, Math.Min(inner, outer), Math.Max(inner, outer), v, v + height, 0, 0.05f, colour, 0.015f);
        }
    }

    /// <summary>A front door centred at u, its sill at v, with a fanlight above it.</summary>
    public static void Door(MeshBuilder opaque, MeshBuilder glass, FacadeFrame frame, float u, float v, float width, float height, Color door, Color trim)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        var left = u - (width / 2);
        var right = u + (width / 2);
        opaque.Box(frame, left, right, v, v + height, 0, 0.04f, door);
        opaque.Box(frame, left + 0.12f, right - 0.12f, v + (height * 0.55f), v + height - 0.15f, 0.04f, 0.06f, Palette.Shade(door, 0.8f));
        var fanlight = Math.Min(0.5f, height * 0.2f);
        Pane(glass, frame, left, right, v + height + Bar, v + height + Bar + fanlight, 0.025f, PaneKind.Plain, Seed(frame, u, v));
        opaque.Box(frame, left - Bar, left, v, v + height + fanlight + (2 * Bar), 0, Proud + 0.02f, trim);
        opaque.Box(frame, right, right + Bar, v, v + height + fanlight + (2 * Bar), 0, Proud + 0.02f, trim);
        opaque.Box(frame, left, right, v + height, v + height + Bar, 0, Proud, trim);
        opaque.Box(frame, left - Bar - 0.05f, right + Bar + 0.05f, v + height + fanlight + Bar, v + height + fanlight + (2 * Bar) + 0.06f, 0, Proud + 0.05f, trim);
    }

    /// <summary>A stone stoop of three steps up to a raised front door.</summary>
    public static void Stoop(MeshBuilder opaque, FacadeFrame frame, float u, float width, float height, Color stone)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        using var kind = opaque.On(SurfaceKind.Stone);
        for (var step = 0; step < 3; step++)
        {
            var top = height * (step + 1) / 3;
            var reach = 1.2f * (3 - step) / 3;
            opaque.Box(frame, u - (width / 2), u + (width / 2), -0.1f, top, 0, reach, stone, 0.02f);
        }
    }

    /// <summary>
    /// A shop front from u0 to u1 on a ground floor of height <paramref name="floor"/>: stall riser, display
    /// window with mullions, a glazed door at one end, a fascia, and sometimes a striped awning.
    /// </summary>
    public static void ShopFront(MeshBuilder opaque, MeshBuilder glass, FacadeFrame frame, float u0, float u1, float floor, Color shop, bool awning, bool doorLeft)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        var fasciaBottom = floor - 0.85f;
        var dark = Palette.Shade(shop, 0.75f);
        opaque.Box(frame, u0 - 0.05f, u1 + 0.05f, fasciaBottom, floor - 0.2f, 0, 0.2f, shop, 0.04f);
        var doorWidth = 1.1f;
        var door0 = doorLeft ? u0 + 0.1f : u1 - 0.1f - doorWidth;
        var door1 = door0 + doorWidth;
        var window0 = doorLeft ? door1 + 0.12f : u0 + 0.1f;
        var window1 = doorLeft ? u1 - 0.1f : door0 - 0.12f;
        Pane(glass, frame, door0, door1, 0, fasciaBottom - 0.1f, 0.03f, PaneKind.Plain, Seed(frame, door0, 0));
        Pane(glass, frame, window0, window1, 0.55f, fasciaBottom - 0.1f, 0.04f, PaneKind.Shop, Seed(frame, window0, 1));
        opaque.Box(frame, window0, window1, -0.05f, 0.55f, 0, 0.08f, dark);
        var posts = new List<float> { u0 - 0.02f, door0 - 0.06f, door1 + 0.06f, u1 + 0.02f };
        var panes = Math.Max(1, (int)Math.Round((window1 - window0) / 1.8f));
        for (var i = 1; i < panes; i++)
        {
            posts.Add(window0 + ((window1 - window0) * i / panes));
        }

        foreach (var post in posts)
        {
            opaque.Box(frame, post - 0.07f, post + 0.07f, 0, fasciaBottom, 0, 0.1f, shop);
        }

        opaque.Box(frame, door0, door1, fasciaBottom - 0.16f, fasciaBottom - 0.04f, 0, 0.08f, shop);
        if (awning)
        {
            Awning(opaque, frame, u0, u1, fasciaBottom - 0.05f, shop);
        }
    }

    /// <summary>A front door beside a bay window that projects from the ground floor (terraces).</summary>
    public static void BayWindow(MeshBuilder opaque, MeshBuilder glass, FacadeFrame frame, float u0, float u1, float floor, Color wall, Color trim)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        const float depth = 0.75f;
        var top = floor - 0.3f;
        using (opaque.On(BuildingDetails.WallKind(wall)))
        {
            opaque.Box(frame, u0, u1, -0.15f, top, -0.1f, depth, wall, 0.05f);
        }

        opaque.Box(frame, u0 - 0.06f, u1 + 0.06f, top, top + 0.16f, -0.1f, depth + 0.08f, trim, 0.03f);
        var face = frame.Moved(0, 0, depth);
        Window(opaque, glass, face, (u0 + u1) / 2, 0.8f, (u1 - u0) * 0.72f, top - 1.15f, trim, true);
        foreach (var side in new[] { -1, 1 })
        {
            var edge = side < 0 ? u0 : u1;
            var sideFrame = FacadeFrame.Facing(frame.At(edge, 0, depth / 2), frame.U * side, depth);
            Pane(glass, sideFrame, 0.15f, depth - 0.15f, 0.8f, top - 0.35f, 0.02f, PaneKind.Plain, Seed(sideFrame, side, 0));
        }
    }

    // A pane's own stream: the same window always has the same curtains.
    private static StableRandom Seed(FacadeFrame frame, float u, float v)
    {
        var at = frame.At(u, v);
        return StableRandom.For("pane", (int)MathF.Round(at.Y * 10), $"{at.X:F1},{at.Z:F1}");
    }

    private static void Awning(MeshBuilder opaque, FacadeFrame frame, float u0, float u1, float top, Color shop)
    {
        const float reach = 1.5f;
        const float drop = 0.8f;
        var stripes = Math.Max(2, (int)Math.Round((u1 - u0) / 0.45f));
        var light = new Color(0.95f, 0.93f, 0.88f);
        for (var i = 0; i < stripes; i++)
        {
            var a = u0 + ((u1 - u0) * i / stripes);
            var b = u0 + ((u1 - u0) * (i + 1) / stripes);
            var colour = i % 2 == 0 ? shop : light;
            opaque.Quad(frame.At(a, top, 0.2f), frame.At(b, top, 0.2f), frame.At(b, top - drop, reach), frame.At(a, top - drop, reach), colour, Vector3.Up + frame.N);
            opaque.Quad(frame.At(a, top, 0.2f), frame.At(b, top, 0.2f), frame.At(b, top - drop, reach), frame.At(a, top - drop, reach), Palette.Shade(colour, 0.7f), Vector3.Down);
            opaque.Panel(frame, a, b, top - drop - 0.28f, top - drop, reach, colour);
        }
    }
}
