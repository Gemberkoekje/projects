using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Builds the town's landmarks from the same boxes, prisms and roofs as the houses: a brick Gothic church whose
/// tower stands over the whole town, and a town hall with a clock turret.
/// </summary>
internal static class LandmarkBuilder
{
    private static readonly Color Brick = new(0.60f, 0.38f, 0.29f);
    private static readonly Color Stone = new(0.86f, 0.82f, 0.74f);
    private static readonly Color Slate = new(0.31f, 0.34f, 0.37f);
    private static readonly Color Lead = new(0.17f, 0.20f, 0.23f);
    private static readonly Color Gold = new(0.86f, 0.66f, 0.24f);
    private static readonly Color Door = new(0.27f, 0.17f, 0.11f);

    /// <summary>
    /// Puts a landmark in a row of houses: takes out the houses in its way and builds it on their front.
    /// </summary>
    /// <param name="rule">The landmark.</param>
    /// <param name="plots">The lot's houses, left to right; those in the way are removed.</param>
    /// <param name="kit">The building kit.</param>
    /// <param name="opaque">Walls and roofs.</param>
    /// <param name="glass">Windows.</param>
    /// <param name="leaves">Climbers.</param>
    /// <returns>The outlines it stands on.</returns>
    public static List<Vector2[]> Build(LandmarkRule rule, List<BuildingPlot> plots, BuildingRules kit, MeshBuilder opaque, MeshBuilder glass, MeshBuilder leaves)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(plots);
        ArgumentNullException.ThrowIfNull(kit);
        if (plots.Count == 0)
        {
            return [];
        }

        // The houses whose fronts touch the stretch the landmark takes.
        var total = plots.Sum(p => p.Width);
        var middle = total * (float)rule.At;
        var (from, to) = (middle - ((float)rule.Width / 2), middle + ((float)rule.Width / 2));
        var (first, last, at) = (-1, -1, 0f);
        for (var i = 0; i < plots.Count; i++)
        {
            var width = plots[i].Width;
            if (at + width > from + 0.5f && at < to - 0.5f)
            {
                first = first < 0 ? i : first;
                last = i;
            }

            at += width;
        }

        if (first < 0)
        {
            return [];
        }

        var (left, right) = (plots[first], plots[last]);
        plots.RemoveRange(first, last - first + 1);
        if (first > 0)
        {
            plots[first - 1] = plots[first - 1] with { RowEnd = true };
        }

        if (first < plots.Count)
        {
            plots[first] = plots[first] with { RowStart = true };
        }

        return rule.Kind switch
        {
            LandmarkKind.Church => ScaledChurch(FacadeFrame.Along(Polygons.To3(left.FrontLeft), Polygons.To3(right.FrontRight)).Moved(left.FrontLeft.DistanceTo(right.FrontRight) / 2, 0, 0), (float)rule.Scale, opaque),
            LandmarkKind.TownHall => TownHall(left, right, kit, opaque, glass, leaves),
            _ => [],
        };
    }

    // Built at the kit's own size, then brought to scale about the middle of its front.
    private static List<Vector2[]> ScaledChurch(FacadeFrame frame, float scale, MeshBuilder opaque)
    {
        var church = new MeshBuilder();
        var outlines = Church(frame, church);
        var origin = frame.At(0, 0);
        opaque.Append(church, origin, scale);
        var middle = new Vector2(origin.X, origin.Z);
        return outlines.Select(o => o.Select(p => middle + ((p - middle) * scale)).ToArray()).ToList();
    }

    // In the frame's terms: u runs right from the church's middle line, n is negative going back from the square.
    private static List<Vector2[]> Church(FacadeFrame frame, MeshBuilder opaque)
    {
        const float tower = 4.7f;
        const float front = -0.6f;
        const float nave = 6.2f;
        const float aisle = 11.2f;
        const float naveFrom = front - (2 * tower);
        const float naveTo = -42;
        const float eaves = 13.5f;
        const float ridge = 23;
        var towerMiddle = frame.At(0, 0, front - tower);

        // The tower: three stages, each a little narrower, with stone bands and buttresses on the corners.
        var bottom = -0.3f;
        foreach (var (half, top) in new[] { (tower, 19f), (tower - 0.45f, 31f), (tower - 0.9f, 41f) })
        {
            using (opaque.On(SurfaceKind.Brick))
            {
                opaque.Box(towerMiddle + (Vector3.Up * ((bottom + top) / 2)), frame.U * half, Vector3.Up * ((top - bottom) / 2), frame.N * half, Brick, 0.08f);
            }

            using (opaque.On(SurfaceKind.Stone))
            {
                opaque.Box(towerMiddle + (Vector3.Up * top), frame.U * (half + 0.28f), Vector3.Up * 0.32f, frame.N * (half + 0.28f), Stone, 0.06f);
            }

            foreach (var side in Sides(frame, towerMiddle, half))
            {
                if (top < 20)
                {
                    continue;
                }

                foreach (var u in new[] { half * 0.55f, half * 1.45f })
                {
                    Arch(opaque, side, u, bottom + 2.2f, 1.5f, top - bottom - 3.6f, Lead);
                }
            }

            bottom = top;
        }

        foreach (var (u, n) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
        {
            using (opaque.On(SurfaceKind.Brick))
            {
                foreach (var (half, top) in new[] { (0.85f, 14f), (0.6f, 26f) })
                {
                    opaque.Box(towerMiddle + (((frame.U * u) + (frame.N * n)) * tower) + (Vector3.Up * top / 2), frame.U * half, Vector3.Up * top / 2, frame.N * half, Palette.Shade(Brick, 0.94f), 0.08f);
                }
            }
        }

        // The clocks, the stone lantern and the spire.
        foreach (var side in Sides(frame, towerMiddle, tower - 0.35f))
        {
            Clock(opaque, side.Moved(tower - 0.35f, 29.2f, 0), 1.45f);
        }

        using (opaque.On(SurfaceKind.Stone))
        {
            opaque.Prism(Octagon(frame, towerMiddle, 3.1f), 41, 48.5f, 0.1f, Stone, Stone);
            opaque.Prism(Octagon(frame, towerMiddle, 3.5f), 48.2f, 48.9f, 0.1f, Stone, Stone);
        }

        for (var i = 0; i < 8; i++)
        {
            var out3 = Out(frame, i / 8f);
            Arch(opaque, FacadeFrame.Facing(towerMiddle + (out3 * 2.88f), out3, 2), 1, 42.2f, 1.15f, 5.2f, Lead);
        }

        Cone(opaque, frame, towerMiddle, 3.4f, 48.9f, 57, 1.1f, Slate);
        Cone(opaque, frame, towerMiddle, 1.5f, 57, 67, 0, Slate);
        opaque.Bar(towerMiddle + (Vector3.Up * 66.5f), towerMiddle + (Vector3.Up * 70), 0.09f, Lead);
        opaque.Box(towerMiddle + (Vector3.Up * 67.4f), Vector3.Right * 0.4f, Vector3.Up * 0.4f, Vector3.Back * 0.4f, Gold, 0.18f);
        opaque.Box(towerMiddle + (Vector3.Up * 69.8f), frame.U * 0.75f, Vector3.Up * 0.32f, frame.N * 0.05f, Gold);

        // The way in, under a tall window.
        var west = frame.Moved(0, 0, front);
        Arch(opaque, west, 0, 0, 2.9f, 5.4f, Door);
        Arch(opaque, west, 0, 7.4f, 2.5f, 8.2f, Lead);

        // Nave, aisles, transept and choir.
        var length = naveFrom - naveTo;
        var naveMiddle = frame.At(0, 0, (naveFrom + naveTo) / 2);
        using (opaque.On(SurfaceKind.Brick))
        {
            opaque.Box(frame, -nave, nave, -0.3f, eaves, naveTo, naveFrom + 0.5f, Brick, 0.05f);
            opaque.Box(frame, -aisle, aisle, -0.3f, 6.6f, naveTo + 5, naveFrom + 3, Brick, 0.05f);
            opaque.Box(frame, -aisle - 2.6f, aisle + 2.6f, -0.3f, eaves, -34, -26, Brick, 0.05f);
        }

        using (opaque.On(SurfaceKind.Slate))
        {
            Shapes.PitchedRoof(opaque, naveMiddle, frame.N, (length / 2) + 0.2f, frame.U, nave + 0.45f, eaves - 0.1f, ridge, Slate, Brick);
            Shapes.PitchedRoof(opaque, frame.At(0, 0, -30), frame.U, aisle + 2.5f, frame.N, 4.4f, eaves - 0.1f, ridge - 1.6f, Slate, Brick);
            foreach (var s in new[] { -1f, 1f })
            {
                opaque.Quad(frame.At(s * (aisle + 0.35f), 6.4f, naveFrom + 3.1f), frame.At(s * (aisle + 0.35f), 6.4f, naveTo + 4.9f), frame.At(s * nave, 10.2f, naveTo + 4.9f), frame.At(s * nave, 10.2f, naveFrom + 3.1f), Slate, (frame.U * s) + Vector3.Up);
            }
        }

        using (opaque.On(SurfaceKind.Brick))
        {
            foreach (var s in new[] { -1f, 1f })
            {
                opaque.Triangle(frame.At(s * nave, 6.6f, naveFrom + 3), frame.At(s * aisle, 6.6f, naveFrom + 3), frame.At(s * nave, 10.1f, naveFrom + 3), Brick, frame.N);
                opaque.Triangle(frame.At(s * nave, 6.6f, naveTo + 5), frame.At(s * aisle, 6.6f, naveTo + 5), frame.At(s * nave, 10.1f, naveTo + 5), Brick, -frame.N);
            }
        }

        foreach (var s in new[] { -1f, 1f })
        {
            var wall = FacadeFrame.Facing(frame.At(s * aisle, 0, 0), frame.U * s, 0);
            var high = FacadeFrame.Facing(frame.At(s * nave, 0, 0), frame.U * s, 0);
            var way = wall.U.Dot(frame.N);
            for (var n = naveFrom + 0.4f; n > naveTo + 6; n -= 4.4f)
            {
                if (n is < -24.5f and > -35.5f)
                {
                    continue;
                }

                Arch(opaque, wall, n * way, 1.7f, 1.9f, 4.3f, Lead);
                Arch(opaque, high, n * way, 10.6f, 1.5f, 2.5f, Lead);
                using (opaque.On(SurfaceKind.Brick))
                {
                    opaque.Box(wall, (n * way) - 2.5f, (n * way) - 1.9f, -0.2f, 5.7f, 0, 1.0f, Palette.Shade(Brick, 0.92f), 0.06f);
                }
            }

            var end = FacadeFrame.Facing(frame.At(s * (aisle + 2.6f), 0, -30), frame.U * s, 0);
            Arch(opaque, end, 0, 3.4f, 3.6f, 10.5f, Lead);
            Arch(opaque, end, 0, 0, 1.9f, 2.9f, Door);
            using (opaque.On(SurfaceKind.Brick))
            {
                foreach (var u in new[] { -4f, 4f })
                {
                    opaque.Box(end, u - 0.45f, u + 0.45f, -0.2f, eaves + 1.4f, -0.4f, 0.9f, Palette.Shade(Brick, 0.92f), 0.06f);
                }
            }
        }

        // The choir's five-sided end, its roof coming to the nave's ridge.
        var ring = Enumerable.Range(0, 6).Select(i => (U: nave * MathF.Cos(i * MathF.PI / 5), N: naveTo - (nave * MathF.Sin(i * MathF.PI / 5)))).ToArray();
        Vector2 Flat(float u, float n) => new(frame.At(u, 0, n).X, frame.At(u, 0, n).Z);
        var apse = Polygons.CounterClockwise(ring.Select(p => Flat(p.U, p.N)).ToArray());
        using (opaque.On(SurfaceKind.Brick))
        {
            opaque.Prism(apse, -0.3f, eaves, 0.05f, Brick, Brick);
        }

        for (var i = 0; i < 5; i++)
        {
            var (a, b) = (frame.At(ring[i].U * 1.06f, eaves - 0.1f, ring[i].N - 0.35f), frame.At(ring[i + 1].U * 1.06f, eaves - 0.1f, ring[i + 1].N - 0.35f));
            var outward = ((a + b) / 2) - frame.At(0, eaves, naveTo);
            using (opaque.On(SurfaceKind.Slate))
            {
                opaque.Triangle(a, b, frame.At(0, ridge, naveTo), Slate, outward + Vector3.Up);
            }

            outward.Y = 0;
            var face = (frame.At(ring[i].U, 0, ring[i].N) + frame.At(ring[i + 1].U, 0, ring[i + 1].N)) / 2;
            Arch(opaque, FacadeFrame.Facing(face, outward.Normalized(), 0), 0, 3.2f, 1.7f, 8.6f, Lead);
        }

        // A little ridge turret over the crossing.
        var crossing = frame.At(0, 0, -30);
        opaque.Prism(Octagon(frame, crossing, 0.8f), ridge - 1, ridge + 2.6f, 0.03f, Lead, Lead);
        Cone(opaque, frame, crossing, 1.0f, ridge + 2.6f, ridge + 8, 0, Slate);

        return
        [
            [Flat(-aisle - 1, 0), Flat(aisle + 1, 0), Flat(aisle + 1, naveTo - nave - 1), Flat(-aisle - 1, naveTo - nave - 1)],
            [Flat(-aisle - 3.8f, -25), Flat(aisle + 3.8f, -25), Flat(aisle + 3.8f, -35), Flat(-aisle - 3.8f, -35)],
        ];
    }

    private static List<Vector2[]> TownHall(BuildingPlot left, BuildingPlot right, BuildingRules kit, MeshBuilder opaque, MeshBuilder glass, MeshBuilder leaves)
    {
        var rules = kit.Lots.First(l => l.Kind == LotKind.CanalHouse) with { BayWidth = 2.7, WindowHeight = 0.64, WindowBoxes = 0 };
        var style = left.Style with
        {
            Floors = 3,
            GroundFloorHeight = 4.7f,
            FloorHeight = 4.0f,
            Roof = RoofType.SideGable,
            Gable = GableType.None,
            GroundFloor = GroundFloorType.Door,
            Pitch = 46,
            WindowWidth = 1.45f,
            Wall = Brick,
            Trim = new Color(0.95f, 0.93f, 0.88f),
            RoofColour = Slate,
            Door = new Color(0.55f, 0.13f, 0.11f),
            Dormer = false,
            Shutters = true,
            SideWindows = true,
        };
        var plot = left with { FrontRight = right.FrontRight, BackRight = right.BackRight, RowStart = true, RowEnd = true, Style = style };
        BuildingKit.Build(plot, rules, kit, opaque, glass, leaves, []);

        // The middle of the front stands a little forward under a stepped gable, with the door up a stoop.
        var width = plot.Width;
        var frame = FacadeFrame.Along(Polygons.To3(plot.FrontLeft), Polygons.To3(plot.FrontRight));
        const float bay = 7.4f;
        const float gable = 7.6f;
        var middle = frame.Moved((width - bay) / 2, 0, 0.45f);
        var outline = Gables.Outline(GableType.Step, bay, gable).Select(p => new Vector2(p.X, p.Y + style.Eaves)).ToArray();
        using (opaque.On(SurfaceKind.Brick))
        {
            opaque.Box(middle, 0, bay, -0.2f, style.Eaves, -0.45f, 0, Brick, 0.03f);
            opaque.Extrude(middle, outline, -0.9f, 0, Brick);
        }

        using (opaque.On(SurfaceKind.Stone))
        {
            opaque.Extrude(middle, Polygons.Offset(outline, 0.16f), -0.84f, -0.06f, style.Trim, true);
            foreach (var v in new[] { style.GroundFloorHeight, style.GroundFloorHeight + style.FloorHeight, style.Eaves })
            {
                opaque.Box(middle, -0.1f, bay + 0.1f, v - 0.12f, v + 0.12f, 0, 0.12f, style.Trim, 0.03f);
            }
        }

        foreach (var u in new[] { bay * 0.2f, bay * 0.5f, bay * 0.8f })
        {
            for (var floor = 1; floor < style.Floors; floor++)
            {
                Openings.Window(opaque, glass, middle, u, style.GroundFloorHeight + ((floor - 1) * style.FloorHeight) + 0.75f, 1.35f, 2.6f, style.Trim, true);
            }
        }

        Openings.Door(opaque, glass, middle, bay / 2, 0.75f, 1.7f, 2.6f, style.Door, style.Trim);
        Openings.Stoop(opaque, middle, bay / 2, 3.4f, 0.75f, Stone);
        Clock(opaque, middle.Moved(bay / 2, style.Eaves + 2.3f, 0), 1.1f);

        // The clock turret astride the ridge.
        var depth = (plot.FrontLeft.DistanceTo(plot.BackLeft) + plot.FrontRight.DistanceTo(plot.BackRight)) / 2;
        var ridge = style.Eaves + (depth / 2 * MathF.Tan(Mathf.DegToRad(style.Pitch)));
        var turret = frame.At(width / 2, 0, -depth / 2);
        opaque.Box(turret + (Vector3.Up * (ridge + 1)), frame.U * 1.7f, Vector3.Up * 2.4f, frame.N * 1.7f, style.Trim, 0.06f);
        opaque.Box(turret + (Vector3.Up * (ridge + 3.5f)), frame.U * 2.0f, Vector3.Up * 0.18f, frame.N * 2.0f, Stone, 0.05f);
        foreach (var side in Sides(frame, turret, 1.7f))
        {
            Clock(opaque, side.Moved(1.7f, ridge + 1.8f, 0), 1.05f);
        }

        for (var i = 0; i < 8; i++)
        {
            var post = turret + (Out(frame, (i + 0.5f) / 8f) * 1.35f);
            opaque.Bar(post + (Vector3.Up * (ridge + 3.6f)), post + (Vector3.Up * (ridge + 6.4f)), 0.12f, style.Trim);
        }

        opaque.Prism(Octagon(frame, turret, 1.75f), ridge + 6.3f, ridge + 6.7f, 0.05f, style.Trim, style.Trim);
        Cone(opaque, frame, turret, 1.6f, ridge + 6.7f, ridge + 8.4f, 0.7f, Slate);
        Cone(opaque, frame, turret, 0.7f, ridge + 8.4f, ridge + 11.4f, 0, Slate);
        opaque.Box(turret + (Vector3.Up * (ridge + 11.5f)), Vector3.Right * 0.24f, Vector3.Up * 0.24f, Vector3.Back * 0.24f, Gold, 0.1f);

        foreach (var u in new[] { bay * 0.04f, bay * 0.96f })
        {
            Flag(opaque, middle.Moved(u, style.GroundFloorHeight + 0.5f, 0));
        }

        return [plot.Footprint];
    }

    // A pointed window or door: a stone surround with a dark opening in it, and a stone bar up the middle of wide ones.
    private static void Arch(MeshBuilder opaque, FacadeFrame frame, float u, float v, float width, float height, Color opening)
    {
        using (opaque.On(SurfaceKind.Stone))
        {
            opaque.Extrude(frame, Pointed(u, v, width + 0.4f, height + 0.3f), -0.1f, 0.10f, Stone, false);
        }

        opaque.Extrude(frame, Pointed(u, v + 0.02f, width, height), 0, 0.13f, opening, false);
        if (opening == Lead)
        {
            var bars = width > 2.2f ? new[] { -width / 5.5f, width / 5.5f } : [0f];
            foreach (var bar in bars)
            {
                opaque.Box(frame, u + bar - 0.06f, u + bar + 0.06f, v, v + (height * 0.82f), 0.1f, 0.17f, Stone);
            }
        }
    }

    // A pointed arch's outline, counter-clockwise: straight sides, then two arcs meeting at the top.
    private static Vector2[] Pointed(float u, float v, float width, float height)
    {
        var half = width / 2;
        var spring = height - Math.Min(height * 0.6f, width * 0.95f);
        var rise = height - spring;
        var points = new List<Vector2> { new(u - half, v), new(u + half, v) };
        const int steps = 4;
        for (var i = 0; i < steps; i++)
        {
            var t = i / (float)steps;
            points.Add(new Vector2(u + (half * MathF.Cos(t * MathF.PI / 2)), v + spring + (rise * MathF.Pow(MathF.Sin(t * MathF.PI / 2), 0.9f) * 0.96f)));
        }

        points.Add(new Vector2(u, v + height));
        for (var i = steps - 1; i >= 0; i--)
        {
            var t = i / (float)steps;
            points.Add(new Vector2(u - (half * MathF.Cos(t * MathF.PI / 2)), v + spring + (rise * MathF.Pow(MathF.Sin(t * MathF.PI / 2), 0.9f) * 0.96f)));
        }

        return [.. points];
    }

    // A clock face at the frame's origin, its hands at ten to seven.
    private static void Clock(MeshBuilder opaque, FacadeFrame at, float radius)
    {
        Vector2[] Disc(float r) => Enumerable.Range(0, 20).Select(i => Vector2.FromAngle(i * Mathf.Tau / 20) * r).ToArray();
        opaque.Extrude(at, Disc(radius), 0, 0.16f, Gold, false);
        opaque.Extrude(at, Disc(radius * 0.88f), 0, 0.19f, new Color(0.10f, 0.13f, 0.20f), false);
        foreach (var (angle, reach) in new[] { (-1.83f, 0.50f), (2.62f, 0.76f) })
        {
            var tip = Vector2.FromAngle(angle) * radius * reach;
            opaque.Bar(at.At(0, 0, 0.21f), at.At(tip.X, tip.Y, 0.21f), radius * 0.045f, Gold);
        }
    }

    // The Dutch flag on a pole leaning out from a front.
    private static void Flag(MeshBuilder opaque, FacadeFrame at)
    {
        var foot = at.At(0, 0);
        var way = ((at.N * 0.75f) + (Vector3.Up * 0.8f)).Normalized();
        opaque.Bar(foot, foot + (way * 4.2f), 0.05f, new Color(0.93f, 0.91f, 0.86f));
        var colours = new[] { new Color(0.68f, 0.16f, 0.17f), new Color(0.95f, 0.94f, 0.91f), new Color(0.16f, 0.28f, 0.53f) };
        for (var i = 0; i < 3; i++)
        {
            var top = foot + (way * (4.1f - (i * 0.55f)));
            var bottom = foot + (way * (3.55f - (i * 0.55f)));
            var drop = Vector3.Down * 1.7f;
            opaque.Quad(top, bottom, bottom + drop, top + drop, colours[i], at.U);
            opaque.Quad(top, bottom, bottom + drop, top + drop, colours[i], -at.U);
        }
    }

    private static IEnumerable<FacadeFrame> Sides(FacadeFrame frame, Vector3 centre, float half) =>
        new[] { frame.N, frame.U, -frame.N, -frame.U }.Select(n => FacadeFrame.Facing(centre + (n * half), n, 2 * half));

    private static Vector3 Out(FacadeFrame frame, float share) => (frame.U * MathF.Cos(share * Mathf.Tau)) + (frame.N * MathF.Sin(share * Mathf.Tau));

    private static Vector2[] Octagon(FacadeFrame frame, Vector3 centre, float radius) =>
        Polygons.CounterClockwise(Enumerable.Range(0, 8)
            .Select(i => centre + (Out(frame, (i + 0.5f) / 8f) * radius))
            .Select(p => new Vector2(p.X, p.Z))
            .ToArray());

    // An eight-sided cone, or part of one when it ends in a top radius.
    private static void Cone(MeshBuilder opaque, FacadeFrame frame, Vector3 centre, float radius, float from, float to, float topRadius, Color colour)
    {
        using (opaque.On(SurfaceKind.Slate))
        {
            for (var i = 0; i < 8; i++)
            {
                var (a, b) = (Out(frame, (i - 0.5f) / 8f), Out(frame, (i + 0.5f) / 8f));
                var facing = a + b + (Vector3.Up * 0.5f);
                var (p, q) = (centre + (a * radius) + (Vector3.Up * from), centre + (b * radius) + (Vector3.Up * from));
                if (topRadius <= 0)
                {
                    opaque.Triangle(p, q, centre + (Vector3.Up * to), colour, facing);
                }
                else
                {
                    opaque.Quad(p, q, centre + (b * topRadius) + (Vector3.Up * to), centre + (a * topRadius) + (Vector3.Up * to), colour, facing);
                }
            }
        }
    }
}
