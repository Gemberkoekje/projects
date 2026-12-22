using System.Threading.Tasks;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Fills the blocks behind the street fronts, as an old Dutch town is filled: behind each shop and canal house an
/// annex and a small paved yard, then a back house, another yard and another back house for as long as the block has
/// room, from all sides until they meet in the middle. Terraces keep gardens.
/// </summary>
internal sealed class CourtBuilder
{
    private const float NarrowestYard = 3.2f;
    private const float LoadingYard = 9;
    private const float DeepestFront = 8;
    private const int JobsPerMesh = 48;
    private readonly List<Action<MeshBuilder, MeshBuilder, MeshBuilder>> jobs = [];
    private readonly GroundPlan plan;
    private readonly BuildingRules rules;
    private readonly float gardenDepth;

    /// <summary>A builder that takes free ground from <paramref name="plan"/>.</summary>
    public CourtBuilder(GroundPlan plan, BuildingRules rules, float gardenDepth)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(rules);
        this.plan = plan;
        this.rules = rules;
        this.gardenDepth = gardenDepth;
    }

    /// <summary>The yards and gardens, for the ground builder to lay out.</summary>
    public List<Yard> Yards { get; } = [];

    /// <summary>The annexes' and back houses' outlines.</summary>
    public List<Vector2[]> Footprints { get; } = [];

    /// <summary>What was built, in parts: walls and roofs, windows, and climbers.</summary>
    public IReadOnlyList<(MeshBuilder Opaque, MeshBuilder Glass, MeshBuilder Leaves)> Meshes { get; private set; } = [];

    /// <summary>
    /// Plans what stands behind the given houses, whose footprints are already on the plan, one house after another;
    /// then builds it all, side by side.
    /// </summary>
    public void Build(IReadOnlyList<(BuildingPlot Plot, LotKind Kind, bool Dense)> houses)
    {
        ArgumentNullException.ThrowIfNull(houses);
        var courts = rules.Courts;
        var walls = rules.Lots.First(l => l.Kind == LotKind.Terrace);

        // Gardens first: the terraces share their blocks with the quays' deeper houses. Outside an old town, the
        // homes over shops have them too.
        foreach (var (plot, _, _) in houses.Where(h => h.Kind == LotKind.Terrace || (h.Kind == LotKind.ShopWithHomes && !h.Dense)))
        {
            var random = StableRandom.For(plot.LotId, plot.Index, "garden");
            var strip = Strip.Behind(plot);
            if (TryTake(ref strip, gardenDepth * random.Range(0.8, 1.0), 4, out var outline))
            {
                Yards.Add(new Yard(plot.LotId, plot.Index, outline, YardKind.Garden));
            }

            // And a front garden, where the street leaves room for one.
            var front = Strip.Before(plot);
            if (plot.Style.GroundFloor != GroundFloorType.ShopFront && TryTake(ref front, DeepestFront, 1.9f, out var forecourt, 0.3f))
            {
                Yards.Add(new Yard(plot.LotId, plot.Index, forecourt, YardKind.Front, BuildingKit.DoorAt(plot, walls) / plot.Width));
            }
        }

        // A shop's ground is paved up to the pavement.
        foreach (var (plot, _, _) in houses.Where(h => !h.Dense && (h.Kind == LotKind.Store || h.Plot.Style.GroundFloor == GroundFloorType.ShopFront)))
        {
            var front = Strip.Before(plot);
            if (TryTake(ref front, DeepestFront, 0.4f, out var outline, 0.2f))
            {
                // It runs on under the pavement, so no grass shows between the two.
                var (left, right) = (outline[2] + ((outline[2] - outline[1]).Normalized() * 0.8f), outline[3] + ((outline[3] - outline[0]).Normalized() * 0.8f));
                Yards.Add(new Yard(plot.LotId, plot.Index, [outline[0], outline[1], left, right], YardKind.Forecourt));
            }
        }

        var strips = new List<(BuildingPlot Plot, Strip Strip)>();
        foreach (var (plot, _, _) in houses.Where(h => h.Dense && h.Kind == LotKind.Store))
        {
            // A store's back is one long wall: a yard for its deliveries, then back houses side by side.
            var strip = Strip.Behind(plot);
            if (!TryTake(ref strip, LoadingYard, 3, out var outline))
            {
                continue;
            }

            Yards.Add(new Yard(plot.LotId, plot.Index, outline, YardKind.Court));
            var parts = Math.Max(1, (int)MathF.Round(strip.Left.DistanceTo(strip.Right) / 7));
            for (var i = 0; i < parts; i++)
            {
                strips.Add((plot with { Index = i }, strip.Part(i, parts)));
            }
        }

        foreach (var (plot, _, _) in houses.Where(h => h.Dense && h.Kind is (LotKind.CanalHouse or LotKind.ShopWithHomes)))
        {
            var random = StableRandom.For(plot.LotId, plot.Index, "yard");
            var strip = Strip.Behind(plot);
            if (!TryTake(ref strip, random.Range(courts.YardDepth.Min, courts.YardDepth.Max), 3, out var outline))
            {
                continue;
            }

            Yards.Add(new Yard(plot.LotId, plot.Index, outline, YardKind.Court));
            if (random.Chance(courts.AnnexChance))
            {
                Annex(plot, outline, random);
            }

            strips.Add((plot, strip));
        }

        // One row at a time all round, so the rows of a block's sides meet halfway.
        for (var row = 1; row <= courts.Rows; row++)
        {
            for (var i = strips.Count - 1; i >= 0; i--)
            {
                var (plot, strip) = strips[i];
                var key = $"{plot.LotId}/court{row}";
                var random = StableRandom.For(key, plot.Index, "back house");
                var near = (strip.Left, strip.Right);
                if (!random.Chance(courts.BackHouseChance) || !TryTake(ref strip, random.Range(courts.BackHouseDepth.Min, courts.BackHouseDepth.Max), (float)courts.BackHouseDepth.Min * 0.8f, out var outline))
                {
                    strips.RemoveAt(i);
                    continue;
                }

                Footprints.Add(outline);
                var house = BackHouse(key, plot.Index, near.Left, near.Right, outline, walls, random);
                jobs.Add((opaque, glass, leaves) => BuildingKit.Build(house, walls, rules, opaque, glass, leaves, []));
                if (TryTake(ref strip, random.Range(courts.YardDepth.Min, courts.YardDepth.Max) * 0.8f, 3, out var yard))
                {
                    Yards.Add(new Yard(key, plot.Index, yard, YardKind.Court));
                    strips[i] = (plot, strip);
                }
                else
                {
                    strips.RemoveAt(i);
                }
            }
        }

        RunJobs();
    }

    // Each part is a mesh of its own, so the renderer can leave out those off the screen.
    private void RunJobs()
    {
        var parts = new (MeshBuilder Opaque, MeshBuilder Glass, MeshBuilder Leaves)[(jobs.Count + JobsPerMesh - 1) / JobsPerMesh];
        Parallel.For(0, parts.Length, i =>
        {
            var part = (Opaque: new MeshBuilder(), Glass: new MeshBuilder(), Leaves: new MeshBuilder());
            foreach (var job in jobs.Skip(i * JobsPerMesh).Take(JobsPerMesh))
            {
                job(part.Opaque, part.Glass, part.Leaves);
            }

            parts[i] = part;
        });
        Meshes = parts;
    }

    // Takes the deepest free piece of the strip up to `depth`, no less than `least`, and moves the strip past it.
    private bool TryTake(ref Strip strip, float depth, float least, out Vector2[] outline, float step = 1.2f)
    {
        for (var d = depth; d >= least; d -= step)
        {
            var left = strip.Left + (strip.LeftWay * d);
            var right = strip.Right + (strip.RightWay * d);
            outline = [strip.Right, strip.Left, left, right];
            if (left.DistanceTo(right) >= NarrowestYard && (right - left).Dot(strip.Right - strip.Left) > 0 && plan.IsFree(outline))
            {
                plan.Take(outline);
                strip = strip with { Left = left, Right = right };
                return true;
            }
        }

        outline = [];
        return false;
    }

    private static BuildingPlot BackHouse(string key, int index, Vector2 left, Vector2 right, Vector2[] outline, LotRules walls, StableRandom random)
    {
        var style = BuildingStyle.Choose(walls, random);
        var front = random.Chance(0.4);
        var flat = !front && random.Chance(0.18);
        style = style with
        {
            Floors = random.Between(1, 3),
            Depth = left.DistanceTo(outline[2]),
            Roof = front ? RoofType.FrontGable : flat ? RoofType.Flat : RoofType.SideGable,
            Gable = front ? GableType.Straight : GableType.None,
            GroundFloor = GroundFloorType.Door,
            HoistBeam = false,
            Dormer = false,
            Pitch = random.Range(38, 50),
            RoofColour = flat ? new Color(0.56f, 0.54f, 0.50f) : style.RoofColour,
        };
        return new BuildingPlot(key, index, left, right, outline[3], outline[2], false, false, index % 2 == 1, style);
    }

    // A lower wing at the back of a house, along one side of its yard, flat-roofed or with a small pitched roof.
    private void Annex(BuildingPlot plot, Vector2[] yard, StableRandom random)
    {
        var depth = Math.Min(yard[1].DistanceTo(yard[2]) - 1.8f, random.Range(rules.Courts.AnnexDepth.Min, rules.Courts.AnnexDepth.Max));
        if (depth < 2)
        {
            return;
        }

        var share = random.Range(0.42, 0.66);
        var (a0, a1) = random.Chance(0.5) ? (0.02f, share) : (1 - share, 0.98f);
        Vector2 At(float a, float metres)
        {
            var near = yard[1].Lerp(yard[0], a);
            return near + ((yard[2].Lerp(yard[3], a) - near).Normalized() * metres);
        }

        Vector2[] outline = [At(a0, 0), At(a1, 0), At(a1, depth), At(a0, depth)];
        var height = random.Chance(0.55) ? random.Range(2.9, 3.4) : random.Range(5.2, 6.2);
        var wall = Palette.Shade(plot.Style.Wall, random.Range(0.86, 1.0));
        var pitched = random.Chance(0.5);
        Footprints.Add(outline);
        jobs.Add((opaque, glass, _) => BuildAnnex(plot, outline, height, wall, pitched, opaque, glass));
    }

    private static void BuildAnnex(BuildingPlot plot, Vector2[] outline, float height, Color wall, bool pitched, MeshBuilder opaque, MeshBuilder glass)
    {
        using (opaque.On(BuildingDetails.WallKind(wall)))
        {
            opaque.Prism(outline, -0.2f, height, 0.05f, wall, wall);
        }

        var width = outline[2].DistanceTo(outline[3]);
        if (pitched)
        {
            var (near, far) = ((outline[0] + outline[1]) / 2, (outline[2] + outline[3]) / 2);
            var depth = near.DistanceTo(far);
            var middle = (near + far) / 2;
            var ridge = Polygons.To3((far - near).Normalized());
            using (opaque.On(SurfaceKind.RoofTile))
            {
                Shapes.PitchedRoof(opaque, Polygons.To3(middle), ridge, (depth / 2) + 0.15f, ridge.Cross(Vector3.Up), (width / 2) + 0.2f, height - 0.1f, height + (width * 0.4f), plot.Style.RoofColour, wall);
            }
        }
        else
        {
            using (opaque.On(SurfaceKind.Gravel))
            {
                opaque.Flat(Polygons.InsetConvex(Polygons.CounterClockwise(outline), 0.18f), height + 0.02f, new Color(0.60f, 0.58f, 0.54f));
            }
        }

        var frame = FacadeFrame.Along(Polygons.To3(outline[2]), Polygons.To3(outline[3]));
        for (var v = 0.9f; v + 1.5f < height; v += 2.8f)
        {
            Openings.Window(opaque, glass, frame, width / 2, v, Math.Min(1.3f, width * 0.5f), 1.3f, plot.Style.Trim, true);
        }
    }

    // The ground behind a house that is still to be used: it runs on along the house's side walls.
    private readonly record struct Strip(Vector2 Left, Vector2 Right, Vector2 LeftWay, Vector2 RightWay)
    {
        public static Strip Behind(BuildingPlot plot) => new(
            plot.BackLeft,
            plot.BackRight,
            (plot.BackLeft - plot.FrontLeft).Normalized(),
            (plot.BackRight - plot.FrontRight).Normalized());

        // The ground before a house, left and right still as seen from the street.
        public static Strip Before(BuildingPlot plot) => new(
            plot.FrontLeft,
            plot.FrontRight,
            (plot.FrontLeft - plot.BackLeft).Normalized(),
            (plot.FrontRight - plot.BackRight).Normalized());

        // One of `parts` strips side by side, counted from the left.
        public Strip Part(int i, int parts)
        {
            var (a, b) = (i / (float)parts, (i + 1) / (float)parts);
            return new Strip(Left.Lerp(Right, a), Left.Lerp(Right, b), LeftWay.Lerp(RightWay, a).Normalized(), LeftWay.Lerp(RightWay, b).Normalized());
        }
    }
}
