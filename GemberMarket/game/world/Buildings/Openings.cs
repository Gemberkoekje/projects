using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// The kit's parts that go in a facade: windows with frames, glazing bars and sills, doors with fanlights,
/// stoops, shop fronts with fascias and awnings, bay windows and the placeholder GemberMarket front.
/// Every part is placed in a facade frame (u along, v up, n out of the wall).
/// </summary>
internal static class Openings
{
    /// <summary>Window glass: the design canvas's dark blue-grey.</summary>
    public static readonly Color Glass = new(0.17f, 0.22f, 0.26f);

    private const float Bar = 0.09f;
    private const float Proud = 0.07f;

    /// <summary>A window centred at u with its bottom at v; glazing bars when <paramref name="bars"/>.</summary>
    public static void Window(MeshBuilder opaque, MeshBuilder glass, FacadeFrame frame, float u, float v, float width, float height, Color trim, bool bars, bool sill = true)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        var left = u - (width / 2);
        var right = u + (width / 2);
        glass.Panel(frame, left, right, v, v + height, 0.025f, Glass);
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
        glass.Panel(frame, left, right, v + height + Bar, v + height + Bar + fanlight, 0.025f, Glass);
        opaque.Box(frame, left - Bar, left, v, v + height + fanlight + (2 * Bar), 0, Proud + 0.02f, trim);
        opaque.Box(frame, right, right + Bar, v, v + height + fanlight + (2 * Bar), 0, Proud + 0.02f, trim);
        opaque.Box(frame, left, right, v + height, v + height + Bar, 0, Proud, trim);
        opaque.Box(frame, left - Bar - 0.05f, right + Bar + 0.05f, v + height + fanlight + Bar, v + height + fanlight + (2 * Bar) + 0.06f, 0, Proud + 0.05f, trim);
    }

    /// <summary>A stone stoop of three steps up to a raised front door.</summary>
    public static void Stoop(MeshBuilder opaque, FacadeFrame frame, float u, float width, float height, Color stone)
    {
        ArgumentNullException.ThrowIfNull(opaque);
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
        glass.Panel(frame, door0, door1, 0, fasciaBottom - 0.1f, 0.03f, Glass);
        glass.Panel(frame, window0, window1, 0.55f, fasciaBottom - 0.1f, 0.04f, Glass);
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
        opaque.Box(frame, u0, u1, -0.15f, top, -0.1f, depth, wall, 0.05f);
        opaque.Box(frame, u0 - 0.06f, u1 + 0.06f, top, top + 0.16f, -0.1f, depth + 0.08f, trim, 0.03f);
        var face = frame.Moved(0, 0, depth);
        Window(opaque, glass, face, (u0 + u1) / 2, 0.8f, (u1 - u0) * 0.72f, top - 1.15f, trim, true);
        foreach (var side in new[] { -1, 1 })
        {
            var edge = side < 0 ? u0 : u1;
            var sideFrame = FacadeFrame.Facing(frame.At(edge, 0, depth / 2), frame.U * side, depth);
            glass.Panel(sideFrame, 0.15f, depth - 0.15f, 0.8f, top - 0.35f, 0.02f, Glass);
        }
    }

    /// <summary>
    /// The placeholder GemberMarket shop front (W2 models the real one): glazing in green mullions, a green fascia
    /// over an orange stripe, a canopy over the entrance and the name on the fascia.
    /// </summary>
    public static void StoreFront(MeshBuilder opaque, MeshBuilder glass, FacadeFrame frame, float width, float floor, BrandRules brand, List<StoreSign> signs)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        ArgumentNullException.ThrowIfNull(brand);
        ArgumentNullException.ThrowIfNull(signs);
        var green = Palette.Parse(brand.Green);
        var orange = Palette.Parse(brand.Orange);
        var u0 = 0.25f;
        var u1 = width - 0.25f;
        var stripe = floor - 1.55f;
        opaque.Box(frame, u0, u1, floor - 1.3f, floor - 0.1f, 0, 0.32f, green, 0.05f);
        opaque.Box(frame, u0, u1, stripe, floor - 1.3f, 0, 0.3f, orange, 0.02f);
        glass.Panel(frame, u0 + 0.2f, u1 - 0.2f, 0.35f, stripe - 0.05f, 0.04f, Glass);
        opaque.Box(frame, u0, u1, -0.05f, 0.35f, 0, 0.12f, green, 0.02f);
        var bays = Math.Max(2, (int)Math.Round((u1 - u0) / 2.6f));
        for (var i = 0; i <= bays; i++)
        {
            var post = u0 + ((u1 - u0) * i / bays);
            opaque.Box(frame, post - 0.1f, post + 0.1f, 0, stripe, 0, 0.14f, green);
        }

        var middle = width / 2;
        glass.Panel(frame, middle - 1.5f, middle + 1.5f, 0, 2.7f, 0.08f, new Color(0.32f, 0.4f, 0.42f));
        opaque.Box(frame, middle - 1.65f, middle + 1.65f, 2.7f, 2.9f, 0, 0.16f, green);
        opaque.Box(frame, middle - 2.6f, middle + 2.6f, stripe - 0.32f, stripe - 0.12f, 0, 1.6f, green, 0.04f);
        opaque.Box(frame, middle - 2.6f, middle + 2.6f, stripe - 0.12f, stripe - 0.06f, 1.45f, 1.62f, orange);
        signs.Add(new StoreSign(frame.At(middle, floor - 0.7f, 0.33f), frame.N, brand.Name, Palette.Parse(brand.Sign), 0.85f));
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
