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
    private static readonly Color Wood = new(0.24f, 0.17f, 0.12f);

    /// <summary>Adds a building that takes in no goods at the back.</summary>
    public static void Build(BuildingPlot plot, LotRules rules, BuildingRules kit, MeshBuilder opaque, MeshBuilder glass, MeshBuilder leaves, List<StoreFrontPlan> stores)
    {
        ArgumentNullException.ThrowIfNull(plot);
        Build(plot, rules, kit, opaque, glass, leaves, stores, new DeliveryPointRule { Map = "", Lot = plot.LotId, Kind = DeliveryPointKind.FrontDoor }, []);
    }

    /// <summary>
    /// Adds a building's parts to the lot's meshes, and a store's ground floor to <paramref name="stores"/>. A store that
    /// takes its goods in at the back gets its doors there, by <paramref name="delivery"/>, and is added to
    /// <paramref name="backs"/>.
    /// </summary>
    public static void Build(BuildingPlot plot, LotRules rules, BuildingRules kit, MeshBuilder opaque, MeshBuilder glass, MeshBuilder leaves, List<StoreFrontPlan> stores, DeliveryPointRule delivery, List<StoreBackPlan> backs)
    {
        ArgumentNullException.ThrowIfNull(plot);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(kit);
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(backs);
        var style = plot.Style;
        var bevel = (float)kit.Bevel;
        var flat = style.Roof == RoofType.Flat;
        var details = StableRandom.For(plot.LotId, plot.Index, "details");
        using (opaque.On(BuildingDetails.WallKind(style.Wall)))
        {
            // A store's lobby lies behind a hole in its front, and the room behind its back door behind one in its back.
            var holes = new List<WallHole>();
            if (style.GroundFloor == GroundFloorType.Store)
            {
                holes.Add(StoreFront(plot).Hole);
                if (delivery.Kind is DeliveryPointKind.BackDoor or DeliveryPointKind.LoadingArea)
                {
                    backs.Add(new StoreBackPlan(plot.LotId, BackFrame(plot), plot.BackRight.DistanceTo(plot.BackLeft), delivery));
                    holes.Add(backs[^1].Hole);
                    StoreBackBuilder.Build(opaque, glass, backs[^1], kit.Brand);
                }
            }

            opaque.Prism(plot.Footprint, -0.3f, style.Eaves, bevel, style.Wall, flat ? style.RoofColour : style.Wall, holes);
        }

        switch (style.Roof)
        {
            case RoofType.FrontGable:
                FrontGableRoof(plot, opaque, glass, details);
                Gable(plot, bevel, opaque, glass);
                break;
            case RoofType.SideGable:
                SideGableRoof(plot, opaque, glass, details);
                break;
            default:
                var front = Front(plot);
                BuildingDetails.FlatRoof(plot, opaque, glass, details);
                opaque.Box(front, -0.06f, plot.Width + 0.06f, style.Eaves - 0.45f, style.Eaves + 0.14f, -0.25f, 0.3f, style.Trim, 0.05f);
                break;
        }

        Facade(plot, rules, opaque, glass, stores, details);
        Back(plot, rules, opaque, glass);
        Ends(plot, opaque, glass, leaves, details);
    }

    private static readonly string[] BoxFlowers = ["#d8443c", "#e58fb0", "#f0c040", "#f4efe6", "#c85a8a"];

    // Chimneys are brick on painted houses too.
    private static Color ChimneyBrick(Color wall) =>
        BuildingDetails.WallKind(wall) == SurfaceKind.Brick ? Palette.Shade(wall, 0.92f) : new Color(0.56f, 0.33f, 0.25f);

    private static StoreFrontPlan StoreFront(BuildingPlot plot) =>
        new(plot.LotId, Front(plot), plot.Width, plot.Style.GroundFloorHeight, plot.Mirrored);

    private static FacadeFrame Front(BuildingPlot plot) => FacadeFrame.Along(Polygons.To3(plot.FrontLeft), Polygons.To3(plot.FrontRight));

    private static FacadeFrame BackFrame(BuildingPlot plot) => FacadeFrame.Along(Polygons.To3(plot.BackRight), Polygons.To3(plot.BackLeft));

    private static float Depth(BuildingPlot plot) => (plot.FrontLeft.DistanceTo(plot.BackLeft) + plot.FrontRight.DistanceTo(plot.BackRight)) / 2;

    // A point on the footprint by fractions: a across the front (0 left, 1 right), b from front (0) to back (1).
    private static Vector3 At(BuildingPlot plot, float a, float b, float y)
    {
        var front = plot.FrontLeft.Lerp(plot.FrontRight, a);
        var back = plot.BackLeft.Lerp(plot.BackRight, a);
        var p = front.Lerp(back, b);
        return new Vector3(p.X, y, p.Y);
    }

    private static void FrontGableRoof(BuildingPlot plot, MeshBuilder opaque, MeshBuilder glass, StableRandom details)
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
            using (opaque.On(SurfaceKind.RoofTile))
            {
                opaque.Quad(e0, e1, At(plot, 0.5f, 1 + back, ridge), At(plot, 0.5f, start, ridge), style.RoofColour, facing + Vector3.Up);
            }

            opaque.Quad(e0, e1, e1 + (Vector3.Down * RoofEdge), e0 + (Vector3.Down * RoofEdge), Palette.Shade(style.RoofColour, 0.8f), facing);
        }

        using (opaque.On(BuildingDetails.WallKind(style.Wall)))
        {
            opaque.Triangle(At(plot, 0, 1, eaves), At(plot, 1, 1, eaves), At(plot, 0.5f, 1, ridge), style.Wall, -frame.N);
            opaque.Triangle(At(plot, 0, start, eaves), At(plot, 1, start, eaves), At(plot, 0.5f, start, ridge), style.Wall, frame.N);
        }

        BuildingDetails.Ridge(opaque, At(plot, 0.5f, start, ridge), At(plot, 0.5f, 1 + back, ridge), style.RoofColour);

        // Chimneys stand by the ridge, one or two to a house, broadside to the street.
        var chimneys = details.Between(1, 2);
        var brick = ChimneyBrick(style.Wall);
        for (var i = 0; i < chimneys; i++)
        {
            var b = chimneys == 1 ? details.Range(0.35, 0.75) : 0.3f + (0.45f * i);
            var a = 0.5f + (details.Range(-0.5, 0.5) / width);
            BuildingDetails.Chimney(opaque, At(plot, a, b, ridge - 0.9f), ridge + details.Range(0.75, 1.15), frame.U, 0.46f, 0.27f, brick, details.Between(1, 3));
        }

        if (details.Chance(0.45))
        {
            // A skylight on either slope, now and then.
            var right = details.Chance(0.5);
            var foot = At(plot, right ? 1 : 0, 0.45f, eaves);
            var rising = (At(plot, 0.5f, 0.45f, ridge) - foot).Normalized();
            var level = (At(plot, 0.5f, 1, ridge) - At(plot, 0.5f, 0, ridge)).Normalized();
            BuildingDetails.Skylight(opaque, glass, foot.Lerp(At(plot, 0.5f, 0.45f, ridge), 0.45f), level, rising, details);
        }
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
        using (opaque.On(BuildingDetails.WallKind(style.Wall)))
        {
            opaque.Extrude(frame, outline, -GableDepth, 0, style.Wall);
        }

        if (style.Gable == GableType.Cornice)
        {
            opaque.Box(frame, -0.06f, width + 0.06f, height - 0.42f, height + 0.1f, -GableDepth - 0.05f, 0.32f, style.Trim, 0.05f);
            return;
        }

        // A stone rim around the gable's edges: the outline grown a little, just behind the wall's face.
        var rim = Polygons.Offset(outline, 0.13f);
        var clip = Polygons.Corners(new Rect2(0.01f, -bevel, width - 0.02f, height + 2));
        foreach (var piece in Polygons.Intersect(rim, clip))
        {
            opaque.Extrude(frame, piece, -GableDepth + 0.04f, -0.03f, style.Trim, false);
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

    private static void SideGableRoof(BuildingPlot plot, MeshBuilder opaque, MeshBuilder glass, StableRandom details)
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
            using (opaque.On(SurfaceKind.RoofTile))
            {
                opaque.Quad(e0, e1, At(plot, 1 + side, 0.5f, ridge), At(plot, -side, 0.5f, ridge), style.RoofColour, facing + Vector3.Up);
            }

            opaque.Quad(e0, e1, e1 + (Vector3.Down * RoofEdge), e0 + (Vector3.Down * RoofEdge), Palette.Shade(style.RoofColour, 0.8f), facing);
        }

        using (opaque.On(BuildingDetails.WallKind(style.Wall)))
        {
            opaque.Triangle(At(plot, 0, 0, eaves), At(plot, 0, 1, eaves), At(plot, 0, 0.5f, ridge), style.Wall, -frame.U);
            opaque.Triangle(At(plot, 1, 0, eaves), At(plot, 1, 1, eaves), At(plot, 1, 0.5f, ridge), style.Wall, frame.U);
        }

        BuildingDetails.Ridge(opaque, At(plot, -side, 0.5f, ridge), At(plot, 1 + side, 0.5f, ridge), style.RoofColour);

        // The chimney stands on the wall shared with the neighbour, on the ridge; a gutter runs along the eaves.
        var party = plot.Mirrored ? 0.06f : 0.94f;
        BuildingDetails.Chimney(opaque, At(plot, party, 0.5f, ridge - 0.8f), ridge + details.Range(0.8, 1.1), frame.N, 0.62f, 0.27f, ChimneyBrick(style.Wall), details.Between(2, 4));
        opaque.Box(frame, 0, width, eaves - drop - 0.12f, eaves - drop + 0.02f, 0.30f, 0.46f, new Color(0.88f, 0.86f, 0.81f), 0.03f);
        if (!style.Dormer && details.Chance(0.55))
        {
            var foot = At(plot, details.Range(0.3, 0.7), 0, eaves);
            var rising = (At(plot, 0.5f, 0.5f, ridge) - At(plot, 0.5f, 0, eaves)).Normalized();
            BuildingDetails.Skylight(opaque, glass, foot + (rising * rise * details.Range(0.5, 0.75)), frame.U, rising, details);
        }

        var backFoot = At(plot, details.Range(0.25, 0.75), 1, eaves);
        var backRising = (At(plot, 0.5f, 0.5f, ridge) - At(plot, 0.5f, 1, eaves)).Normalized();
        BuildingDetails.Skylight(opaque, glass, backFoot + (backRising * rise * 0.6f), frame.U, backRising, details);

        if (style.Dormer && width >= 4.4f && rise > 2.2f)
        {
            // A dormer on the front slope, a fifth of the way back.
            var back = 0.2f * depth;
            var slopeAt = eaves - drop + ((back + 0.35f) / ((depth / 2) + 0.35f) * (rise + drop));
            var dormerWidth = Math.Min(2.6f, 0.45f * width);
            var u0 = (width - dormerWidth) / 2;
            var top = slopeAt + 1.45f;
            opaque.Box(frame, u0, u0 + dormerWidth, slopeAt - 0.5f, top, -(depth / 2), -back, Palette.Shade(style.Trim, 0.9f), 0.04f);
            opaque.Box(frame, u0 - 0.12f, u0 + dormerWidth + 0.12f, top, top + 0.14f, -(depth / 2), -back + 0.15f, style.RoofColour, 0.03f);
            Openings.Window(opaque, glass, frame.Moved(0, 0, -back), width / 2, slopeAt + 0.1f, dormerWidth - 0.55f, 1.0f, style.Trim, true, false);
        }
    }

    private static void Facade(BuildingPlot plot, LotRules rules, MeshBuilder opaque, MeshBuilder glass, List<StoreFrontPlan> stores, StableRandom details)
    {
        var style = plot.Style;
        var frame = Front(plot);
        var width = plot.Width;
        var ground = style.GroundFloorHeight;
        var columns = Math.Max(1, (int)Math.Round(width / rules.BayWidth));
        var windowWidth = Math.Min(style.WindowWidth, width / columns * 0.6f);
        var brickwork = BuildingDetails.WallKind(style.Wall) == SurfaceKind.Brick;
        var grand = rules.Kind == LotKind.CanalHouse && details.Chance(0.5);
        var bands = style.Gable == GableType.Step && brickwork;
        var boxes = rules.Kind != LotKind.Store && details.Chance(rules.WindowBoxes);
        var flower = Palette.Parse(details.Pick(BoxFlowers));
        for (var floor = 1; floor < style.Floors; floor++)
        {
            var bottom = ground + ((floor - 1) * style.FloorHeight);
            var height = style.FloorHeight * (float)rules.WindowHeight * (floor == 1 && rules.Kind == LotKind.CanalHouse ? 1.1f : 1f);
            var sill = bottom + ((style.FloorHeight - height) * 0.55f);
            for (var j = 0; j < columns; j++)
            {
                var u = width * (j + 0.5f) / columns;
                Openings.Window(opaque, glass, frame, u, sill, windowWidth, height, style.Trim, true);
                if (brickwork)
                {
                    BuildingDetails.Lintel(opaque, frame, u, sill + height + 0.1f, windowWidth, style.Wall, style.Trim, grand);
                }

                if (boxes && floor == 1)
                {
                    BuildingDetails.WindowBox(opaque, frame, u, sill, windowWidth, flower, details);
                }
            }

            if (bands)
            {
                // The pale stone layers of a step-gabled front.
                using (opaque.On(SurfaceKind.Stone))
                {
                    opaque.Box(frame, 0.05f, width - 0.05f, bottom - 0.07f, bottom + 0.07f, 0, 0.035f, Palette.Shade(style.Trim, 0.9f));
                }
            }
        }

        if (rules.Kind is LotKind.CanalHouse or LotKind.ShopWithHomes && style.Roof != RoofType.SideGable)
        {
            BuildingDetails.Downpipe(opaque, frame, plot.Mirrored ? 0.13f : width - 0.13f, style.Eaves - 0.1f);
        }

        var doorColumn = plot.Mirrored ? columns - 1 : 0;
        var stone = Palette.Shade(style.Trim, 0.82f);
        switch (style.GroundFloor)
        {
            case GroundFloorType.StoopDoor:
            case GroundFloorType.Door:
                var raised = style.GroundFloor == GroundFloorType.StoopDoor ? 0.75f : 0;
                var doorU = DoorAt(plot, rules);
                if (raised > 0)
                {
                    BuildingDetails.Plinth(opaque, frame, width, 0.09f, doorU, doorU);
                }
                else
                {
                    BuildingDetails.Plinth(opaque, frame, width, 0.45f, doorU - 0.65f, doorU + 0.65f);
                }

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
                Openings.Door(opaque, glass, frame, DoorAt(plot, rules), 0, 1.0f, Math.Min(2.2f, ground - 0.6f), style.Door, style.Trim);
                Openings.BayWindow(opaque, glass, frame, left ? 1.85f : 0.45f, left ? width - 0.45f : width - 1.85f, ground, style.Wall, style.Trim);
                break;
            case GroundFloorType.Store:
                stores.Add(StoreFront(plot));
                break;
            default:
                break;
        }
    }

    /// <summary>How far along the front, from the left, the middle of a house's door is, in metres.</summary>
    /// <param name="plot">The house.</param>
    /// <param name="rules">Its lot kind's rules.</param>
    /// <returns>The distance.</returns>
    public static float DoorAt(BuildingPlot plot, LotRules rules)
    {
        ArgumentNullException.ThrowIfNull(plot);
        ArgumentNullException.ThrowIfNull(rules);
        var width = plot.Width;
        if (plot.Style.GroundFloor == GroundFloorType.BayWindow)
        {
            return plot.Mirrored ? width - 0.95f : 0.95f;
        }

        var columns = Math.Max(1, (int)Math.Round(width / rules.BayWidth));
        return columns == 1 ? width * 0.32f : width * ((plot.Mirrored ? columns - 1 : 0) + 0.5f) / columns;
    }

    private static void Back(BuildingPlot plot, LotRules rules, MeshBuilder opaque, MeshBuilder glass)
    {
        var style = plot.Style;
        var frame = BackFrame(plot);
        var width = plot.BackRight.DistanceTo(plot.BackLeft);
        var columns = Math.Max(1, (int)Math.Round(width / rules.BayWidth));
        var windowWidth = Math.Min(style.WindowWidth, width / columns * 0.55f);
        // Behind a store's back wall lie its stockrooms, not windows.
        for (var floor = rules.Kind == LotKind.Store ? 1 : 0; floor < style.Floors; floor++)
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

    private static void Ends(BuildingPlot plot, MeshBuilder opaque, MeshBuilder glass, MeshBuilder leaves, StableRandom details)
    {
        var style = plot.Style;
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
            if (details.Chance(0.55) && length > 6)
            {
                // A climber somewhere up the bare end wall.
                var foot = details.Range(0.2, 0.6) * length;
                BuildingDetails.Climber(leaves, frame, foot, Math.Min(length - 0.3f, foot + details.Range(2.5, 4.5)), style.Eaves * details.Range(0.55, 0.95), details);
            }

            if (!style.SideWindows)
            {
                continue;
            }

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
