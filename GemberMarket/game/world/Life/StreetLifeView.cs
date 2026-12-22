using System.Threading.Tasks;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Streets;
using GemberMarket.Presentation.World.Traffic;
using GemberMarket.StreetLife;
using Godot;
using Numerics = System.Numerics;

namespace GemberMarket.Presentation.World.Life;

/// <summary>
/// The other people in the built world: cars, cyclists and people on foot (<see cref="TownLife"/>), drawn where they
/// are at any moment. Decoration: it looks at the simulation's vehicles and gives way to them, and nothing looks back.
/// </summary>
internal sealed class StreetLifeView
{
    // Roads outside the built area live this far from it, or from where a feed's vehicles drive.
    private const float Beyond = 450;

    // Up to this far from the camera people's legs move, and up to that far people and cars are drawn.
    private const float NearPeople = 150;
    private const float FarPeople = 650;
    private const float FarCars = 2600;

    // Nobody covers more than this many metres per second, so who is far away needn't be looked at every frame.
    private const float Fastest = 30;

    // How long the town has lived when it is first seen, and how much of its past is kept, in seconds.
    private const double SettlingIn = 25;
    private const double Kept = 20;

    // A van that is about to be unloaded needs room behind it: this much, from so long before.
    private const float RoomToUnload = 7;
    private const double RoomFrom = 15;

    private readonly Node3D root;
    private readonly LifeRules rules;
    private readonly IReadOnlyList<Stretch> stretches;
    private readonly bool live;
    private readonly CarPainter cars;
    private readonly PeoplePainter people;
    private readonly Dictionary<Traveller, Seen> seen = [];

    private StreetLifeView(BuiltWorld world, LifeRules rules, IReadOnlyList<Stretch> stretches, bool live)
    {
        this.rules = rules;
        this.stretches = stretches;
        this.live = live;
        root = new Node3D { Name = "Street life" };
        world.Root.AddChild(root);
        cars = new CarPainter(root, rules.Cars, world.Models);
        people = new PeoplePainter(root);
    }

    /// <summary>When the town may first be seen, in seconds: everybody is on their way by then.</summary>
    public static double Opening => SettlingIn;

    /// <summary>A town that lives on for as long as it is watched.</summary>
    /// <param name="world">The built world.</param>
    /// <param name="rules">How much moves.</param>
    /// <param name="speeds">The road types' maximum speeds.</param>
    /// <returns>The view.</returns>
    public static StreetLifeView Live(BuiltWorld world, LifeRules rules, RoadTypesFile speeds)
    {
        ArgumentNullException.ThrowIfNull(world);
        var selection = world.Selection;
        var roads = Roads(world, line => line.Points.Any(p => Polygons.DistanceToOutline(selection.Region, p) < Beyond));
        var network = Network(world, roads, speeds, world.StandingModels);
        var life = new TownLife(network, rules, _ => -1, Barriers(world, Opening), Seed(world), 0, new HashSet<ulong>());
        life.AdvanceTo(SettlingIn);
        return new StreetLifeView(world, rules, [new Stretch(0, double.PositiveInfinity, life)], true);
    }

    /// <summary>The town while a feed's vehicles drive through it, worked out beforehand for the stretches that are shown.</summary>
    /// <param name="world">The built world.</param>
    /// <param name="rules">How much moves.</param>
    /// <param name="speeds">The road types' maximum speeds.</param>
    /// <param name="feed">The feed, in that world.</param>
    /// <param name="shown">The stretches of the feed that are shown, in its seconds.</param>
    /// <returns>The view.</returns>
    public static StreetLifeView Around(BuiltWorld world, LifeRules rules, RoadTypesFile speeds, FeedPlayer feed, IEnumerable<(double From, double To)> shown)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(feed);
        var started = Time.GetTicksMsec();
        var windows = Joined(shown);
        var route = windows
            .SelectMany(w => Enumerable.Range(0, (int)((w.To - w.From) / 3) + 1).Select(i => w.From + (i * 3)))
            .SelectMany(time => feed.Vehicles.Where(v => time >= v.Drive.Start && time <= v.Drive.End).Select(v => v.Drive.PoseAt(time).At))
            .ToList();
        var roads = Roads(world, line => route.Exists(p => line.DistanceTo(p) < Beyond));
        var network = Network(world, roads, speeds, world.StandingModels.Where(m => !m.StandIn));
        var stretches = new Stretch[windows.Count];
        List<ScriptedMover> Scripted() => [.. Movers(feed), .. Barriers(world, feed.Start)];
        Parallel.For(0, windows.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount / 2) }, i =>
        {
            var (from, to) = windows[i];
            stretches[i] = new Stretch(from, to, TownLife.Around(network, rules, feed.DensityOf, Scripted(), Seed(world) + (ulong)i, from - SettlingIn, to + 1));
        });
        var unsolved = stretches.Sum(s => s.Life.InTheWay.Count);
        GD.Print($"GemberMarket world: worked out {stretches.Length} stretches of street life round the feed in {Time.GetTicksMsec() - started} ms; {unsolved} still get in a vehicle's way.");
        return new StreetLifeView(world, rules, stretches, false);
    }

    /// <summary>Shows a moment, as seen from a camera.</summary>
    /// <param name="time">In seconds; a live town must be shown in order.</param>
    /// <param name="camera">Where the camera is.</param>
    public void Show(double time, Vector3 camera)
    {
        var life = (stretches.LastOrDefault(s => s.From <= time) ?? stretches[0]).Life;
        if (live)
        {
            // A little ahead, because a moment is drawn as part of a line through the steps round it.
            life.AdvanceTo(time + (2 * TownLife.Step));
            life.Forget(time - Kept);
        }

        root.Visible = true;
        cars.Clear();
        people.Clear();
        foreach (var who in life.Travellers)
        {
            if (!seen.TryGetValue(who, out var mine))
            {
                seen[who] = mine = new Seen();
            }

            var reach = who.Kind == TravellerKind.Car ? FarCars : FarPeople;
            if (Math.Abs(time - mine.At) * Fastest < mine.Distance - reach - camera.DistanceTo(mine.From) || !who.TryPose(time, out var pose))
            {
                continue;
            }

            var at = new Vector2(pose.At.X, pose.At.Y);
            var distance = camera.DistanceTo(Polygons.To3(at));
            (mine.At, mine.Distance, mine.From) = (time, distance, camera);
            if (distance > reach)
            {
                continue;
            }

            if (who.Kind == TravellerKind.Car)
            {
                cars.Add(who, pose, time);
            }
            else
            {
                AddPerson(who, mine, pose, at, distance);
            }
        }

        cars.Show();
        people.Show();
        if (seen.Count > (2 * life.Travellers.Count) + 100)
        {
            var here = life.Travellers.ToHashSet();
            seen.Keys.Where(t => !here.Contains(t)).ToList().ForEach(t => seen.Remove(t));
        }
    }

    /// <summary>Takes everybody out of sight, until the next <see cref="Show"/>.</summary>
    public void Hide() => root.Visible = false;

    /// <summary>Takes everybody out of the world.</summary>
    public void Remove()
    {
        root.GetParent()?.RemoveChild(root);
        root.QueueFree();
    }

    private void AddPerson(Traveller who, Seen mine, TravellerPose pose, Vector2 at, float distance)
    {
        if (mine.People.Length == 0)
        {
            mine.People = Enumerable.Range(0, who.Kind == TravellerKind.Walker ? who.Model : 1).Select(i => Person.Of(rules, who, i)).ToArray();
        }

        var forward = new Vector3(pose.Forward.X, 0, pose.Forward.Y);
        if (who.Kind == TravellerKind.Cyclist)
        {
            people.AddCyclist(mine.People[0], Polygons.To3(at, RoadHeight.Carriageway), forward, pose.Distance, pose.Speed, pose.Bend, pose.Signal);
            return;
        }

        var height = pose.Way.Kind == WayKind.Crossing && pose.Along > pose.Way.Road.From && pose.Along < pose.Way.Road.To ? RoadHeight.Carriageway : Layers.Area(AreaKind.Square);
        var left = new Vector2(pose.Forward.Y, -pose.Forward.X);
        for (var i = 0; i < mine.People.Length; i++)
        {
            // Side by side, a little out of step.
            var beside = mine.People.Length == 1 ? Vector2.Zero : left * (i == 0 ? 0.33f : -0.33f);
            var place = Polygons.To3(at + beside, height);
            if (distance > NearPeople)
            {
                people.AddFar(mine.People[i], place, forward);
            }
            else
            {
                people.AddWalker(mine.People[i], place, forward, pose.Distance + (i * 0.31), Math.Clamp(pose.Speed / 1.1f, 0, 1));
            }
        }
    }

    // Stretches that follow on each other closely are one, so that whoever is in the picture stays there.
    private static List<(double From, double To)> Joined(IEnumerable<(double From, double To)> shown)
    {
        var joined = new List<(double From, double To)>();
        foreach (var (from, to) in shown.OrderBy(s => s.From))
        {
            if (joined.Count > 0 && from < joined[^1].To + SettlingIn)
            {
                joined[^1] = (joined[^1].From, Math.Max(to, joined[^1].To));
            }
            else
            {
                joined.Add((from, to));
            }
        }

        return joined;
    }

    private static ulong Seed(BuiltWorld world) => StableRandom.Hash(world.Map.Id);

    private static List<SelectedSegment> Roads(BuiltWorld world, Func<Polyline, bool> isNear) =>
        [.. world.Selection.Segments, .. world.Selection.Outlying.Where(s => isNear(s.Line))];

    private static StreetNetwork Network(BuiltWorld world, List<SelectedSegment> roads, RoadTypesFile speeds, IEnumerable<StandingModel> standing)
    {
        var models = standing.ToList();
        var lines = roads.ToDictionary(r => r.Index);
        var maximum = speeds.RoadTypes.ToDictionary(t => t.Type, t => t.Speed);
        StreetShape Shape(int index)
        {
            var (record, line) = (lines[index].Record, lines[index].Line);
            var profile = RoadProfile.Of(record, world.Kit.Streets);
            var walked = record.RoadType != RoadType.Motorway && world.Selection.NearHouses(line.PointAt(line.Length / 2), 60);
            return new StreetShape(
                profile.CarriageHalf,
                profile.OuterHalf,
                profile.PavementHalf,
                (float)world.Kit.Streets.Roads[record.RoadType].LaneWidth,
                record.SpeedLimit > 0 ? record.SpeedLimit : maximum[record.RoadType],
                walked,
                !models.Exists(m => line.DistanceTo(m.At) < profile.CarriageHalf + (m.Width / 2) - 0.4f));
        }

        bool IsFree(Numerics.Vector2 at, float room)
        {
            var point = new Vector2(at.X, at.Y);
            return world.IsFree(point, room) && !models.Exists(m => m.DistanceTo(point) < room);
        }

        return StreetNetwork.Create(world.Map, lines.Keys, Shape, IsFree);
    }

    // The barriers of the level crossings while they are closed: something still across the lanes, for the cars to stop at.
    private static List<ScriptedMover> Barriers(BuiltWorld world, double start) => world.Moving.Barriers.Select(b =>
    {
        var rear = new Numerics.Vector2(b.At.X, b.At.Y);
        var front = rear + (new Numerics.Vector2(b.Forward.X, b.Forward.Y) * 0.4f);
        return new ScriptedMover(time => b.IsClosed(time - start) ? new ScriptedPose(true, rear, front, b.Half, 0, 0) : default, false);
    }).ToList();

    // The feed's vehicles, and whoever unloads them.
    private static List<ScriptedMover> Movers(FeedPlayer feed)
    {
        static Numerics.Vector2 To2(Vector2 at) => new(at.X, at.Y);
        var movers = new List<ScriptedMover>();
        foreach (var vehicle in feed.Vehicles)
        {
            var drive = vehicle.Drive;
            movers.Add(new ScriptedMover(
                time =>
                {
                    if (time < drive.Start || time > drive.End)
                    {
                        return default;
                    }

                    var pose = drive.PoseAt(time);
                    var reach = pose.Forward * (vehicle.Length / 2);
                    var unloads = drive.Unloading.Any(u => time > u.From - RoomFrom && time < u.To + 1);
                    return new ScriptedPose(true, To2(pose.At - reach), To2(pose.At + reach), vehicle.Width / 2, (float)pose.Speed, unloads ? RoomToUnload : 0);
                },
                false));
            foreach (var stop in vehicle.Stops)
            {
                movers.Add(new ScriptedMover(
                    time => stop.TryDriver(time, out var driver, out var cage) ? new ScriptedPose(true, To2(driver), To2(cage), 0.4f, 0, 0) : default,
                    true));
            }
        }

        return movers;
    }

    // The street life of a stretch of time.
    private sealed record Stretch(double From, double To, TownLife Life);

    // What is known of a traveller: how they look, and how far away they were when last looked at.
    private sealed class Seen
    {
        public Person[] People = [];
        public double At = double.NegativeInfinity;
        public float Distance;
        public Vector3 From;
    }
}
