using GemberMarket.Core.Map;

namespace GemberMarket.StreetLife;

/// <summary>
/// The street life of a town: cars that follow each other and give way where roads meet, cyclists they overtake, and
/// people who walk the pavements and cross when it is safe. It is decoration: it looks at how busy the roads are and
/// at the simulation's vans, and changes neither. The same town and seed always live the same life, worked out step by
/// step; what has been worked out can be shown in any order.
/// </summary>
public sealed partial class TownLife
{
    /// <summary>The length of a step, in seconds.</summary>
    public const double Step = 0.1;

    private const float Delta = (float)Step;
    private const ulong CarsSeed = 0xCA25;
    private const ulong CyclistsSeed = 0xB1C5;
    private const ulong WalkersSeed = 0xFEE7;

    // A road that ends within this distance isn't worth driving into, for somebody who has to come out of nowhere.
    private const float ShortDeadEnd = 150;

    // Nobody waits on a lane shorter than this: they drive on over the next junction, or wait before the last one.
    private const float ShortLane = 16;

    // So many ways ahead they look for a lane that is long enough to wait on.
    private const int MostPlanned = 10;

    // The highest maximum speed, in m/s, of a lane that cyclists share.
    private const float MostBesideCyclists = 50.5f / 3.6f;

    private readonly StreetNetwork network;
    private readonly LifeRules rules;
    private readonly Func<int, double> densityOf;
    private readonly List<ScriptedMover> vehicles;
    private readonly List<ScriptedMover> people;
    private readonly ulong seed;
    private readonly IReadOnlySet<ulong> without;

    // Who is on each way, the foremost first.
    private readonly List<Traveller>[] on;
    private readonly List<Traveller> moving = [];
    private readonly List<Traveller> all = [];
    private readonly List<(Traveller Who, Way Turn)>[] held;
    private readonly HashSet<ulong> inTheWay = [];

    // The lanes from which a turn may be asked for, and how far the turn starts past the end of each.
    private readonly List<(Way Lane, float Far)>[] feeders;
    private readonly List<Way> gates;
    private int step;

    // The number of cars at the start; no more come in than there is room for.
    private readonly int usual;

    /// <summary>Fills the streets, as they are at a moment.</summary>
    /// <param name="network">Where everybody can go.</param>
    /// <param name="rules">How much moves and how it looks.</param>
    /// <param name="densityOf">How full a segment is, 0 to 1, as the frame buffer says; negative to go by the rules.</param>
    /// <param name="scripted">What moves by itself, and has the right of way.</param>
    /// <param name="seed">Which life the town lives.</param>
    /// <param name="start">The moment, in seconds.</param>
    /// <param name="without">Travellers to leave out, by their keys.</param>
    public TownLife(StreetNetwork network, LifeRules rules, Func<int, double> densityOf, IEnumerable<ScriptedMover> scripted, ulong seed, double start, IReadOnlySet<ulong> without)
    {
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(densityOf);
        ArgumentNullException.ThrowIfNull(scripted);
        ArgumentNullException.ThrowIfNull(without);
        this.network = network;
        this.rules = rules;
        this.densityOf = densityOf;
        this.seed = seed;
        this.without = without;
        var movers = scripted.ToList();
        vehicles = movers.Where(m => !m.OnFoot).ToList();
        people = movers.Where(m => m.OnFoot).ToList();
        on = network.Ways.Select(_ => new List<Traveller>()).ToArray();
        held = network.Junctions.Select(_ => new List<(Traveller, Way)>()).ToArray();
        crossing = network.Junctions.Select(j => new int[j.Arms.Count]).ToArray();
        waiting = network.Junctions.Select(j => new float[j.Arms.Count]).ToArray();
        feeders = network.Ways.Select(w => FeedersOf(w, 0)).ToArray();
        gates = network.Ways.Where(w => w.Kind is WayKind.Lane or WayKind.BikeLane && w.Previous.Count == 0 && w.Length > ShortDeadEnd).ToList();
        step = (int)Math.Round(start / Step);
        Fill();
        Array.ForEach(on, KeepSafe);
        usual = moving.Count(t => t.Kind == TravellerKind.Car);
        foreach (var traveller in all)
        {
            traveller.Remember();
        }
    }

    /// <summary>Where everybody can go.</summary>
    public StreetNetwork Network => network;

    /// <summary>Everybody who has been in the streets and isn't forgotten.</summary>
    public IReadOnlyList<Traveller> Travellers => all;

    /// <summary>Up to when it has been worked out, in seconds.</summary>
    public double Time => step * Step;

    /// <summary>Who came too close to a scripted vehicle or person.</summary>
    public IReadOnlySet<ulong> InTheWay => inTheWay;

    /// <summary>
    /// Works out the life round scripted vehicles from beginning to end. Whoever would get in a vehicle's way in spite of
    /// everything is left out, and the town lives its life again without them.
    /// </summary>
    /// <param name="network">Where everybody can go.</param>
    /// <param name="rules">How much moves and how it looks.</param>
    /// <param name="densityOf">How full a segment is, 0 to 1; negative to go by the rules.</param>
    /// <param name="scripted">What moves by itself.</param>
    /// <param name="seed">Which life the town lives.</param>
    /// <param name="start">From when.</param>
    /// <param name="end">Until when.</param>
    /// <returns>The life, worked out until the end.</returns>
    public static TownLife Around(StreetNetwork network, LifeRules rules, Func<int, double> densityOf, IReadOnlyList<ScriptedMover> scripted, ulong seed, double start, double end)
    {
        const int tries = 8;
        var without = new HashSet<ulong>();
        for (var i = 1; ; i++)
        {
            var life = new TownLife(network, rules, densityOf, scripted, seed, start, new HashSet<ulong>(without));
            life.AdvanceTo(end);
            if (life.InTheWay.Count == 0 || i == tries)
            {
                return life;
            }

            without.UnionWith(life.InTheWay);
        }
    }

    /// <summary>Works out what happens until a moment.</summary>
    /// <param name="time">The moment, in seconds.</param>
    public void AdvanceTo(double time)
    {
        while (Time < time)
        {
            Tick();
        }
    }

    /// <summary>Forgets what happened before a moment.</summary>
    /// <param name="time">The moment, in seconds.</param>
    public void Forget(double time)
    {
        var before = (int)(time / Step);
        all.RemoveAll(t => t.Gone && t.Seen.To < time);
        foreach (var traveller in all)
        {
            traveller.Forget(before);
        }
    }

    private void Tick()
    {
        step++;
        ComeIn();
        HurryBeforeVehicles();
        CountWaiting();
        foreach (var way in on)
        {
            for (var i = 0; i < way.Count; i++)
            {
                if (way[i].Kind == TravellerKind.Walker)
                {
                    DecideOnFoot(way[i], i);
                }
                else
                {
                    Decide(way[i], i);
                }
            }
        }

        foreach (var traveller in moving)
        {
            Move(traveller);
        }

        moving.RemoveAll(t => t.Gone);
        foreach (var way in on)
        {
            Sort(way);
        }

        foreach (var traveller in moving)
        {
            traveller.Remember();
        }

        LookOutForVehicles();
    }

    // The lane before a turn, and where that is too short to wait on also the lanes before it.
    private static List<(Way Lane, float Far)> FeedersOf(Way turn, float far)
    {
        var result = new List<(Way, float)>();
        foreach (var lane in turn.Kind is WayKind.Turn or WayKind.BikeTurn && far < 60 ? turn.Previous : [])
        {
            result.Add((lane, far));
            if (lane.Length < ShortLane)
            {
                foreach (var before in lane.Previous)
                {
                    result.AddRange(FeedersOf(before, far + lane.Length + before.Length));
                }
            }
        }

        return result;
    }

    // --- Who is there.
    private void Fill()
    {
        foreach (var way in network.Ways)
        {
            // A piece that joins nothing is left empty, unless it is a road through the country, from one end of the map to the other.
            if ((way.Next.Count == 0 && way.Previous.Count == 0 && way.Length <= ShortDeadEnd) || (way.Kind is WayKind.Lane or WayKind.BikeLane && way.Length < ShortLane))
            {
                continue;
            }

            if (way.Kind == WayKind.Lane)
            {
                Scatter(way, TravellerKind.Car, CarsPerMetre(way) * way.Length, 9);
            }

            if (HasCyclists(way))
            {
                Scatter(way, TravellerKind.Cyclist, CyclistsPerMetre(way) * way.Length, 7);
            }

            if (way.Kind == WayKind.Pavement && way.Next.Count > 0)
            {
                Scatter(way, TravellerKind.Walker, rules.WalkersPerKm[Type(way)] / 4000 * way.Length, 1.2f);
            }
        }
    }

    // Nobody starts faster than they can brake for whoever is ahead.
    private static void KeepSafe(List<Traveller> way)
    {
        for (var i = 1; i < way.Count; i++)
        {
            var gap = Math.Max(0, way[i - 1].Rear - way[i].Front - 2.5f);
            way[i].Speed = Math.Min(way[i].Speed, way[i - 1].Speed + MathF.Sqrt(2 * 1.5f * gap));
        }
    }

    private RoadType Type(Way way) => network.Map.Segment(way.Segment).RoadType;

    private double CarsPerMetre(Way way)
    {
        var density = densityOf(way.Segment);
        return Math.Min(0.6, density >= 0 ? density : rules.Density[Type(way)]) / rules.JamSpacing;
    }

    // Nobody cycles among cars that drive faster than 50 km/h.
    private double CyclistsPerMetre(Way way) =>
        way.Kind == WayKind.Lane && way.MaximumSpeed > MostBesideCyclists ? 0 : rules.BicyclesPerKm[Type(way)] / 2000;

    // The way cyclists take along a road: its bike lane, or else the lane beside the kerb.
    private bool HasCyclists(Way way) =>
        way.Kind == WayKind.BikeLane
        || (way.Kind == WayKind.Lane && way.Lane == 0 && Type(way) != RoadType.Motorway && !HasBikeLane(way));

    private bool HasBikeLane(Way lane) =>
        network.Junctions[lane.Junction].Arriving.Any(w => w.Kind == WayKind.BikeLane && w.Segment == lane.Segment && w.Reverse == lane.Reverse);

    // Spreads so many travellers over a way, on average, each at least some metres from the next.
    private void Scatter(Way way, TravellerKind kind, double expected, float room)
    {
        var dice = new Dice(KeyOf(kind, way, 0));
        var count = (int)expected + (dice.Chance(expected - (int)expected) ? 1 : 0);
        for (var i = 0; i < count; i++)
        {
            var at = way.Length * (i + dice.Range(0.1, 0.9)) / count;
            var key = KeyOf(kind, way, i + 1);
            if (at > 3 && at < way.Length - 3 && on[way.Index].TrueForAll(t => Math.Abs(t.Along - at) > (room + t.Length) / 2))
            {
                Enter(kind, key, way, at);
            }
        }

        Sort(on[way.Index]);
    }

    // The roads that lead out of what is shown bring new traffic in, as much as they carry.
    private void ComeIn()
    {
        var cars = moving.Count(t => t.Kind == TravellerKind.Car);
        foreach (var way in gates)
        {
            var last = on[way.Index].Count > 0 ? on[way.Index][^1].Rear : float.MaxValue;
            if (last < 14)
            {
                continue;
            }

            var dice = new Dice(KeyOf(TravellerKind.None, way, step));
            if (way.Kind == WayKind.Lane && cars < usual && dice.Chance(CarsPerMetre(way) * way.MaximumSpeed * 0.93 * Step))
            {
                Enter(TravellerKind.Car, KeyOf(TravellerKind.Car, way, step + 1_000_000), way, 3);
            }
            else if (HasCyclists(way) && dice.Chance(CyclistsPerMetre(way) * 4.5 * Step))
            {
                Enter(TravellerKind.Cyclist, KeyOf(TravellerKind.Cyclist, way, step + 1_000_000), way, 1);
            }

            KeepSafe(on[way.Index]);
        }
    }

    private ulong KeyOf(TravellerKind kind, Way way, int number)
    {
        var purpose = kind switch
        {
            TravellerKind.Car => CarsSeed,
            TravellerKind.Cyclist => CyclistsSeed,
            TravellerKind.Walker => WalkersSeed,
            _ => 0UL,
        };
        var dice = new Dice(seed ^ (purpose << 48) ^ ((ulong)way.Index << 24) ^ (ulong)number);
        return (ulong)(dice.Next() * (1UL << 53)) ^ (purpose << 48);
    }

    private void Enter(TravellerKind kind, ulong key, Way way, float at)
    {
        if (without.Contains(key))
        {
            return;
        }

        var dice = new Dice(key);
        Traveller traveller;
        switch (kind)
        {
            case TravellerKind.Car:
                var model = dice.Pick([.. rules.Cars.Select(c => (float)c.Weight)]);
                var car = rules.Cars[model];
                traveller = new Traveller(kind, key, model, (float)car.Length, (float)car.Width, (float)car.WheelBase / 2, way, at, step)
                {
                    Pace = dice.Range(rules.CarPace[0], rules.CarPace[1]),
                };
                traveller.Speed = Math.Min(way.SpeedAt(at) * traveller.Pace * 0.8f, MathF.Sqrt(3 * Math.Max(0, way.Length - at - 5)));
                break;
            case TravellerKind.Cyclist:
                traveller = new Traveller(kind, key, 0, 1.8f, 0.6f, 0.55f, way, at, step)
                {
                    Pace = dice.Range(rules.CyclingSpeed[0], rules.CyclingSpeed[1]) / 3.6f,
                    Side = way.BikeSide,
                    SideWanted = way.BikeSide,
                };
                traveller.Speed = traveller.Pace * 0.9f;
                break;
            default:
                var together = dice.Chance(rules.CoupleChance) ? 2 : 1;
                traveller = new Traveller(kind, key, together, 0.4f, together == 2 ? 1.2f : 0.5f, 0, way, at, step)
                {
                    Pace = dice.Range(rules.WalkingSpeed[0], rules.WalkingSpeed[1]) / 3.6f,
                };
                traveller.Speed = traveller.Pace;
                break;
        }

        all.Add(traveller);
        moving.Add(traveller);
        on[way.Index].Add(traveller);
        Choose(traveller);
    }

    // --- Where they go.
    private void Choose(Traveller traveller, params ReadOnlySpan<Way> not)
    {
        var plan = new List<Way>();
        var way = traveller.Way;
        while (way.Next.Count > 0 && (plan.Count == 0 || (way.Length < ShortLane && plan.Count < MostPlanned)))
        {
            var next = Next(traveller, way, not);
            plan.Add(next);
            if (next.Kind is not (WayKind.Turn or WayKind.BikeTurn))
            {
                break;
            }

            way = next.Next[0];
            plan.Add(way);
        }

        traveller.Plan(plan);
    }

    private Way Next(Traveller traveller, Way way, ReadOnlySpan<Way> not)
    {
        var dice = new Dice(traveller.Key ^ ((ulong)way.Index * 0x9E3779B97F4A7C15) ^ ((ulong)step << 20));
        Span<float> weights = stackalloc float[Math.Min(way.Next.Count, 32)];
        for (var i = 0; i < weights.Length; i++)
        {
            weights[i] = not.Contains(way.Next[i]) ? 0 : Appeal(traveller, way, way.Next[i]);
        }

        var choice = dice.Pick(weights);
        if (choice < 0)
        {
            // Nothing it likes: anything it can do.
            for (var i = 0; i < weights.Length; i++)
            {
                weights[i] = CanTake(traveller, way.Next[i]) ? 1 : 0;
            }

            choice = Math.Max(0, dice.Pick(weights));
        }

        return way.Next[choice];
    }

    private static bool CanTake(Traveller traveller, Way next) => traveller.Kind != TravellerKind.Car || next.Kind != WayKind.BikeTurn;

    // How much a traveller wants to go a way: the busier a road, the more go there, and straight on is easiest.
    private float Appeal(Traveller traveller, Way way, Way next)
    {
        if (!CanTake(traveller, next))
        {
            return 0;
        }

        switch (next.Kind)
        {
            case WayKind.Turn or WayKind.BikeTurn:
                var target = next.Next[0];
                if (target.Next.Count == 0 && target.Length < ShortDeadEnd)
                {
                    return 0;
                }

                var straight = Math.Abs(next.Bend) < 0.5f ? 1.6f : 1;
                if (traveller.Kind == TravellerKind.Cyclist)
                {
                    return next.Kind == WayKind.Turn && HasBikeLane(target) ? 0 : straight * (float)CyclistsPerMetre(target) * 1000;
                }

                return straight * (float)(CarsPerMetre(target) * target.MaximumSpeed) * Room(target);
            case WayKind.Crossing:
                return way.Kind == WayKind.Pavement ? 0.12f : 0.04f;
            case WayKind.Corner:
                // Back the way one came only at the end of the pavement.
                return next.Arms.In == next.Arms.Out ? 0.0001f : 0.8f;
            default:
                return 1;
        }
    }

    // The share of drivers that isn't put off by the queue on a road.
    private float Room(Way lane)
    {
        var standing = 0;
        foreach (var who in on[lane.Index])
        {
            standing += who.Speed < 2 ? 1 : 0;
        }

        return 1 / (1 + (2f * standing));
    }

    // --- Moving on.
    private void Move(Traveller traveller)
    {
        traveller.Speed = Math.Max(0, traveller.Speed + (traveller.Acceleration * Delta));
        traveller.Along += traveller.Speed * Delta;
        var side = traveller.SideWanted - traveller.Side;
        var most = Math.Min(0.9f, 0.25f * traveller.Speed) * Delta;
        traveller.Side += Math.Clamp(side, -most, most);
        while (traveller.Along >= traveller.Way.Length)
        {
            if (traveller.Ahead.Count == 0)
            {
                on[traveller.Way.Index].Remove(traveller);
                Release(traveller, true);
                traveller.Leave();
                return;
            }

            var next = traveller.Ahead[0];
            on[traveller.Way.Index].Remove(traveller);
            traveller.Along -= traveller.Way.Length;
            if (traveller.Way.Kind == WayKind.Crossing && traveller.MayGo)
            {
                StepOff(traveller);
            }

            traveller.Way = next;
            traveller.Ahead.RemoveAt(0);
            on[next.Index].Add(traveller);
            if (traveller.Kind == TravellerKind.Cyclist)
            {
                traveller.SideWanted = next.BikeSide;
            }

            if (next.Kind is not (WayKind.Turn or WayKind.BikeTurn))
            {
                traveller.MayGo = false;
                traveller.Waited = 0;
                if (traveller.Ahead.Count == 0)
                {
                    Choose(traveller);
                }
            }
        }

        if (traveller.Kind == TravellerKind.Cyclist && traveller.Way.Kind == WayKind.Lane && traveller.Ahead.Count > 0 && traveller.Way.Length - traveller.Along < 5)
        {
            // Off the kerb in time for a sharp corner.
            traveller.SideWanted = Math.Min(traveller.Way.BikeSide, traveller.Ahead[0].BikeSide);
        }

        Release(traveller, false);
    }

    // Gives back the right to the turns its tail is clear of, or to all.
    private void Release(Traveller traveller, bool all)
    {
        for (var i = traveller.Holds.Count - 1; i >= 0; i--)
        {
            var turn = traveller.Holds[i];
            if (all || traveller.TailPast(turn) > turn.ClearFrom)
            {
                traveller.Holds.RemoveAt(i);
                held[turn.Junction].RemoveAll(h => h.Who == traveller && h.Turn == turn);
            }
        }
    }

    // The foremost first; nearly sorted already.
    private static void Sort(List<Traveller> way)
    {
        for (var i = 1; i < way.Count; i++)
        {
            var who = way[i];
            var k = i - 1;
            for (; k >= 0 && way[k].Along < who.Along; k--)
            {
                way[k + 1] = way[k];
            }

            way[k + 1] = who;
        }
    }
}
