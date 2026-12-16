using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Assembles one building from the kit's parts: a bevelled body on its footprint, a roof (front gable behind a
/// decorative gable, side gable with dormers, or flat behind a cornice), the street facade's ground floor and
/// window rows, and plainer windows at the back and on exposed ends. A store's ground floor is left to the
/// store-front modules: the kit only plans it (<see cref="StoreFrontBuilder"/>).
/// </summary>
internal static class BuildingKit
{
    private const float GableDepth = 0.45f;
    private const float RoofEdge = 0.15f;
    private static readonly Color Wood = FinishTag.With(new Color(0.24f, 0.17f, 0.12f), Finish.Wood);

    /// <summary>Adds a building's parts to the lot's meshes, and a store's ground floor to <paramref name="stores"/>.</summary>
    public static void Build(BuildingPlot plot, LotRules rules, BuildingRules kit, MeshBuilder opaque, MeshBuilder glass, List<StoreFrontPlan> stores)
    {
        ArgumentNullException.ThrowIfNull(plot);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(kit);
        var style = plot.Style;
        var bevel = (float)kit.Bevel;
        var flat = style.Roof == RoofType.Flat;
        opaque.Prism(plot.Footprint, -0.3f, style.Eaves, bevel, style.Wall, flat ? style.RoofColour : style.Wall);
        switch (style.Roof)
        {
            case RoofType.FrontGable:
                FrontGableRoof(plot, opaque);
                Gable(plot, bevel, opaque, glass);
                break;
            case RoofType.SideGable:
                SideGableRoof(plot, opaque, glass);
                break;
            default:
                var front = Front(plot);
                opaque.Box(front, -0.06f, plot.Width + 0.06f, style.Eaves - 0.45f, style.Eaves + 0.14f, -0.25f, 0.3f, style.Trim, 0.05f);
                break;
        }

        Facade(plot, rules, opaque, glass, stores);
        Back(plot, rules, opaque, glass);
        Ends(plot, opaque, glass);
    }

    private static FacadeFrame Front(BuildingPlot plot) => FacadeFrame.Along(Polygons.To3(plot.FrontLeft), Polygons.To3(plot.FrontRight));

    private static float Depth(BuildingPlot plot) => (plot.FrontLeft.DistanceTo(plot.BackLeft) + plot.FrontRight.DistanceTo(plot.BackRight)) / 2;

    // A point on the footprint by fractions: a across the front (0 left, 1 right), b from front (0) to back (1).
    private static Vector3 At(BuildingPlot plot, float a, float b, float y)
    {
        var front = plot.FrontLeft.Lerp(plot.FrontRight, a);
        var back = plot.BackLeft.Lerp(plot.BackRight, a);
        var p = front.Lerp(back, b);
        return new Vector3(p.X, y, p.Y);
    }

    private static void FrontGableRoof(BuildingPlot plot, MeshBuilder opaque)
    {
        var style = plot.Style;
        var width = plot.Width;
        var depth = Depth(plot);
        var cornice = style.Gable == GableType.Cornice;
        var pitch = cornice ? Math.Min(style.Pitch, 42) : style.Pitch;
        var slope = (float)Math.Tan(Mathf.DegToRad(pitch));
        var rise = width / 2 * slope;
        var start = (cornice ? 0.8f : GableDepth) / depth;
        var side = 0.12f / width;
        var back = 0.3f / depth;
        var eaves = style.Eaves;
        var drop = 0.12f * slope;
        var ridge = eaves + rise;
        var frame = Front(plot);
        foreach (var (a, facing) in new[] { (-side, -frame.U), (1 + side, frame.U) })
        {
            var e0 = At(plot, a, start, eaves - drop);
            var e1 = At(plot, a, 1 + back, eaves - drop);
            opaque.Quad(e0, e1, At(plot, 0.5f, 1 + back, ridge), At(plot, 0.5f, start, ridge), style.RoofColour, facing + Vector3.Up);
            opaque.Quad(e0, e1, e1 + (Vector3.Down * RoofEdge), e0 + (Vector3.Down * RoofEdge), Palette.Shade(style.RoofColour, 0.8f), facing);
        }

        opaque.Triangle(At(plot, 0, 1, eaves), At(plot, 1, 1, eaves), At(plot, 0.5f, 1, ridge), style.Wall, -frame.N);
        opaque.Triangle(At(plot, 0, start, eaves), At(plot, 1, start, eaves), At(plot, 0.5f, start, ridge), style.Wall, frame.N);
    }

    private static void Gable(BuildingPlot plot, float bevel, MeshBuilder opaque, MeshBuilder glass)
    {
        var style = plot.Style;
        var width = plot.Width;
        var height = Gables.Height(style.Gable, width, style.Pitch);
        var frame = Front(plot).Moved(0, style.Eaves, 0);
        var outline = Gables.Outline(style.Gable, width, height)
            .Select(p => p.Y <= 0 ? new Vector2(p.X, -bevel) : p)
            .ToArray();
        opaque.Extrude(frame, outline, -GableDepth, 0, style.Wall);
        if (style.Gable == GableType.Cornice)
        {
            opaque.Box(frame, -0.06f, width + 0.06f, height - 0.42f, height + 0.1f, -GableDepth - 0.05f, 0.32f, style.Trim, 0.05f);
            return;
        }

        // A stone rim around the gable's edges: the outline grown a little, just behind the wall's face.
        var rim = Polygons.Offset(outline, 0.13f);
        var clip = Polygons.Corners(new Rect2(0.01f, -bevel, width - 0.02f, height + 2));
        var stone = FinishTag.With(style.Trim, Finish.Stone);
        foreach (var piece in Polygons.Intersect(rim, clip))
        {
            opaque.Extrude(frame, piece, -GableDepth + 0.04f, -0.03f, stone, false);
        }

        var neck = Gables.NeckWidth(style.Gable, width);
        var windowWidth = Math.Clamp(neck - 0.75f, 0.55f, 0.95f);
        var windowHeight = Math.Min(1.5f, 0.3f * height);
        if (height > 2.4f)
        {
            Openings.Window(opaque, glass, frame, width / 2, 0.55f, windowWidth, windowHeight, style.Trim, true);
        }

        if (style.HoistBeam && height > 3.4f)
        {
            var bottom = 0.55f + windowHeight + 0.55f;
            var room = height - 1.35f - bottom;
            if (room > 0.6f)
            {
                Openings.Window(opaque, glass, frame, width / 2, bottom, windowWidth * 0.85f, Math.Min(1.2f, room), style.Trim, false);
            }

            opaque.Box(frame, (width / 2) - 0.09f, (width / 2) + 0.09f, height - 1.08f, height - 0.84f, -0.1f, 0.9f, Wood);
        }
    }

    private static void SideGableRoof(BuildingPlot plot, MeshBuilder opaque, MeshBuilder glass)
    {
        var style = plot.Style;
        var width = plot.Width;
        var depth = Depth(plot);
        var slope = (float)Math.Tan(Mathf.DegToRad(style.Pitch));
        var rise = depth / 2 * slope;
        var side = 0.05f / width;
        var over = 0.35f / depth;
        var eaves = style.Eaves;
        var drop = 0.35f * slope;
        var ridge = eaves + rise;
        var frame = Front(plot);
        foreach (var (b, facing) in new[] { (-over, frame.N), (1 + over, -frame.N) })
        {
            var e0 = At(plot, -side, b, eaves - drop);
            var e1 = At(plot, 1 + side, b, eaves - drop);
            opaque.Quad(e0, e1, At(plot, 1 + side, 0.5f, ridge), At(plot, -side, 0.5f, ridge), style.RoofColour, facing + Vector3.Up);
            opaque.Quad(e0, e1, e1 + (Vector3.Down * RoofEdge), e0 + (Vector3.Down * RoofEdge), Palette.Shade(style.RoofColour, 0.8f), facing);
        }

        opaque.Triangle(At(plot, 0, 0, eaves), At(plot, 0, 1, eaves), At(plot, 0, 0.5f, ridge), style.Wall, -frame.U);
        opaque.Triangle(At(plot, 1, 0, eaves), At(plot, 1, 1, eaves), At(plot, 1, 0.5f, ridge), style.Wall, frame.U);

        if (style.Dormer && width >= 4.4f && rise > 2.2f)
        {
            // A dormer on the front slope, a fifth of the way back.
            var back = 0.2f * depth;
            var slopeAt = eaves - drop + ((back + 0.35f) / ((depth / 2) + 0.35f) * (rise + drop));
            var dormerWidth = Math.Min(2.6f, 0.45f * width);
            var u0 = (width - dormerWidth) / 2;
            var top = slopeAt + 1.45f;
            opaque.Box(frame, u0, u0 + dormerWidth, slopeAt - 0.5f, top, -(depth / 2), -back, style.Wall, 0.04f);
            opaque.Box(frame, u0 - 0.12f, u0 + dormerWidth + 0.12f, top, top + 0.14f, -(depth / 2), -back + 0.15f, style.RoofColour, 0.03f);
            Openings.Window(opaque, glass, frame.Moved(0, 0, -back), width / 2, slopeAt + 0.1f, dormerWidth - 0.55f, 1.0f, style.Trim, true, false);
        }
    }

    private static void Facade(BuildingPlot plot, LotRules rules, MeshBuilder opaque, MeshBuilder glass, List<StoreFrontPlan> stores)
    {
        var style = plot.Style;
        var frame = Front(plot);
        var width = plot.Width;
        var ground = style.GroundFloorHeight;
        var columns = Math.Max(1, (int)Math.Round(width / rules.BayWidth));
        var windowWidth = Math.Min(style.WindowWidth, width / columns * 0.6f);
        for (var floor = 1; floor < style.Floors; floor++)
        {
            var bottom = ground + ((floor - 1) * style.FloorHeight);
            var height = style.FloorHeight * (float)rules.WindowHeight * (floor == 1 && rules.Kind == LotKind.CanalHouse ? 1.1f : 1f);
            var sill = bottom + ((style.FloorHeight - height) * 0.55f);
            for (var j = 0; j < columns; j++)
            {
                Openings.Window(opaque, glass, frame, width * (j + 0.5f) / columns, sill, windowWidth, height, style.Trim, true);
            }
        }

        var doorColumn = plot.Mirrored ? columns - 1 : 0;
        var stone = FinishTag.With(Palette.Shade(style.Trim, 0.82f), Finish.Stone);
        switch (style.GroundFloor)
        {
            case GroundFloorType.StoopDoor:
            case GroundFloorType.Door:
                var raised = style.GroundFloor == GroundFloorType.StoopDoor ? 0.75f : 0;
                var doorU = columns == 1 ? width * 0.32f : width * (doorColumn + 0.5f) / columns;
                Openings.Door(opaque, glass, frame, doorU, raised, 1.05f, Math.Min(2.3f, ground - raised - 0.75f), style.Door, style.Trim);
                if (raised > 0)
                {
                    Openings.Stoop(opaque, frame, doorU, 1.9f, raised, stone);
                }

                var windowBottom = raised > 0 ? 1.15f : 0.9f;
                var windowHeight = ground - windowBottom - 0.55f;
                for (var j = 0; j < columns; j++)
                {
                    var u = columns == 1 ? width * 0.72f : width * (j + 0.5f) / columns;
                    if (j == doorColumn && columns > 1)
                    {
                        continue;
                    }

                    Openings.Window(opaque, glass, frame, u, windowBottom, windowWidth, windowHeight, style.Trim, true);
                    if (style.Shutters)
                    {
                        Openings.Shutters(opaque, frame, u, windowBottom, windowWidth, windowHeight, style.Door);
                    }

                    if (raised > 0)
                    {
                        Openings.Window(opaque, glass, frame, u, 0.12f, windowWidth * 0.8f, 0.42f, style.Trim, false, false);
                    }
                }

                opaque.Box(frame, 0.1f, width - 0.1f, ground - 0.1f, ground + 0.06f, 0, 0.06f, style.Trim);
                break;
            case GroundFloorType.ShopFront:
                var homeDoor = width > 6.4f;
                var shop0 = homeDoor && !plot.Mirrored ? 1.55f : 0.3f;
                var shop1 = homeDoor && plot.Mirrored ? width - 1.55f : width - 0.3f;
                Openings.ShopFront(opaque, glass, frame, shop0, shop1, ground, style.Shop, style.Awning, plot.Mirrored);
                if (homeDoor)
                {
                    Openings.Door(opaque, glass, frame, plot.Mirrored ? width - 0.85f : 0.85f, 0, 0.9f, Math.Min(2.3f, ground - 0.9f), style.Door, style.Trim);
                }

                break;
            case GroundFloorType.BayWindow:
                var left = !plot.Mirrored;
                Openings.Door(opaque, glass, frame, left ? 0.95f : width - 0.95f, 0, 1.0f, Math.Min(2.2f, ground - 0.6f), style.Door, style.Trim);
                Openings.BayWindow(opaque, glass, frame, left ? 1.85f : 0.45f, left ? width - 0.45f : width - 1.85f, ground, style.Wall, style.Trim);
                break;
            case GroundFloorType.Store:
                stores.Add(new StoreFrontPlan(plot.LotId, frame, width, ground, plot.Mirrored));
                break;
            default:
                break;
        }
    }

    private static void Back(BuildingPlot plot, LotRules rules, MeshBuilder opaque, MeshBuilder glass)
    {
        var style = plot.Style;
        var frame = FacadeFrame.Along(Polygons.To3(plot.BackRight), Polygons.To3(plot.BackLeft));
        var width = plot.BackRight.DistanceTo(plot.BackLeft);
        var columns = Math.Max(1, (int)Math.Round(width / rules.BayWidth));
        var windowWidth = Math.Min(style.WindowWidth, width / columns * 0.55f);
        for (var floor = 0; floor < style.Floors; floor++)
        {
            var bottom = floor == 0 ? 0 : style.GroundFloorHeight + ((floor - 1) * style.FloorHeight);
            var storey = floor == 0 ? style.GroundFloorHeight : style.FloorHeight;
            var height = storey * 0.5f;
            for (var j = 0; j < columns; j++)
            {
                Openings.Window(opaque, glass, frame, width * (j + 0.5f) / columns, bottom + ((storey - height) * 0.55f), windowWidth, height, style.Trim, false);
            }
        }
    }

    private static void Ends(BuildingPlot plot, MeshBuilder opaque, MeshBuilder glass)
    {
        var style = plot.Style;
        if (!style.SideWindows)
        {
            return;
        }

        var sides = new List<(Vector2 From, Vector2 To, bool FromFront)>();
        if (plot.RowStart)
        {
            sides.Add((plot.BackLeft, plot.FrontLeft, false));
        }

        if (plot.RowEnd)
        {
            sides.Add((plot.FrontRight, plot.BackRight, true));
        }

        foreach (var (from, to, fromFront) in sides)
        {
            var frame = FacadeFrame.Along(Polygons.To3(from), Polygons.To3(to));
            var length = from.DistanceTo(to);
            for (var floor = 1; floor < style.Floors; floor++)
            {
                var bottom = style.GroundFloorHeight + ((floor - 1) * style.FloorHeight);
                var height = style.FloorHeight * 0.52f;
                for (var along = 2.2f; along < length - 1.6f; along += 3.4f)
                {
                    var u = fromFront ? along : length - along;
                    Openings.Window(opaque, glass, frame, u, bottom + ((style.FloorHeight - height) * 0.55f), 0.95f, height, style.Trim, true);
                }
            }
        }
    }
}
