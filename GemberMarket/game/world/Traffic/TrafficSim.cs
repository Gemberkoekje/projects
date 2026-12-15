using GemberMarket.Core.Visual;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// The living street's decorative cars and cyclists (W3, BUILD_BRIEF §8.2). Each follows the vehicle ahead with
/// the intelligent driver model; at a junction it asks to cross and waits at the line until no one holds a path
/// that crosses its own. Where approaches merge into one lane they take turns, first come first served (zipper
/// merging); where paths cross, a smaller road gives way to a busier one. Vehicles come in where lanes enter the
/// built area and leave where they leave it, as many as the frame buffer's segment densities ask for.
/// The feed's vans move on their own (golden rule 2): traffic queues behind them, keeps out of the paths they
/// are about to take across junctions, keeps ahead of them, and squeezes past one stopped at the kerb where there's
/// room beside it, or keeps out of its lane where there isn't.
/// Deterministic: a fixed step and one seeded random stream, so the same start gives the same street.
/// </summary>
internal sealed class TrafficSim
{
    // How far short of its lane's end a vehicle waiting to cross stops, in metres.
    private const float StopShort = 0.4f;

    // How far ahead a driver looks for the vehicle in front, in metres.
    private const float Horizon = 90;

    // Stand-ins for a bicycle's size, in metres.
    private const float BikeLength = 1.8f;
    private const float BikeWidth = 0.65f;

    private readonly LaneNetwork network;
    private readonly TrafficRules rules;
    private readonly IReadOnlyList<Edge> edges;
    private readonly List<Mover> movers = [];
    private readonly List<Occupant>[] occupants;
    private readonly List<int> touched = [];
    private readonly int[] held;
    private readonly int[] reserved;
    private readonly double[] pendingSince;
    private readonly int[] pendingPriority;
    private readonly float[] targetCars;
    private readonly float[] targetBikes;
    private readonly int[] carCount;
    private readonly int[] bikeCount;
    private readonly float[] speedFactor;
    private readonly double[] nextCar;
    private readonly double[] nextBike;
    private readonly double modelWeight;
    private readonly string seed;
    private readonly List<Dictionary<int, double>> escorts = [];
    private readonly bool[] closedToCars;
    private readonly bool[] closedToBikes;
    private readonly float widestCar;
    private IReadOnlyList<FeedVan> vans = [];
    private StableRandom random;
    private int made;

    /// <summary>A street over a network, with the kit's rules and a seed for its random stream.</summary>
    public TrafficSim(LaneNetwork network, TrafficRules rules, string seed)
    {
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(seed);
        this.network = network;
        this.rules = rules;
        this.seed = seed;
        edges = network.Edges;
        var n = edges.Count;
        occupants = Enumerable.Range(0, n).Select(_ => new List<Occupant>()).ToArray();
        held = new int[n];
        reserved = new int[n];
        pendingSince = new double[n];
        pendingPriority = new int[n];
        targetCars = new float[n];
        targetBikes = new float[n];
        carCount = new int[n];
        bikeCount = new int[n];
        speedFactor = new float[n];
        nextCar = new double[n];
        nextBike = new double[n];
        modelWeight = rules.Models.Sum(m => m.Weight);
        closedToCars = new bool[n];
        closedToBikes = new bool[n];
        widestCar = (float)rules.Models.Max(m => m.Width);
        Array.Fill(pendingSince, double.MaxValue);
        Array.Fill(pendingPriority, int.MinValue);
        random = StableRandom.For(seed, 0, "traffic");
    }

    /// <summary>The cars and cyclists on the street now.</summary>
    public IReadOnlyList<Mover> Movers => movers;

    /// <summary>The network they drive on.</summary>
    public LaneNetwork Network => network;

    /// <summary>The street's time, in seconds of the day.</summary>
    public double Time { get; private set; }

    /// <summary>Empties the street and fills every lane at its density, as at <paramref name="time"/>.</summary>
    public void Reset(double time, FrameBuffer frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        movers.Clear();
        Array.Clear(held);
        made = 0;
        random = StableRandom.For(seed, 0, "traffic");
        Time = time;
        ReadFrame(frame);
        foreach (var lane in edges.Where(e => e.IsLane))
        {
            Fill(lane, DecorKind.Car, targetCars[lane.Index]);
            Fill(lane, DecorKind.Bike, targetBikes[lane.Index]);
            nextCar[lane.Index] = time + (random.NextDouble() * 4);
            nextBike[lane.Index] = time + (random.NextDouble() * 4);
        }
    }

    /// <summary>Moves the street on by one step.</summary>
    /// <param name="dt">The step, in seconds; at most the kit's step.</param>
    /// <param name="frame">The frame buffer at the new time: segment densities and speeds.</param>
    /// <param name="vans">The feed's vans at the new time.</param>
    public void Step(double dt, FrameBuffer frame, IReadOnlyList<FeedVan> vans)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(vans);
        Time += dt;
        this.vans = vans;
        ReadFrame(frame);
        Occupy();
        Close();
        Reserve();
        Grant();
        Drive((float)dt);
        Spawn();
    }

    // Targets and speeds from the frame buffer: a lane at density 1 holds a vehicle per jam spacing.
    private void ReadFrame(FrameBuffer frame)
    {
        var segments = frame.Segments;
        foreach (var edge in edges)
        {
            if (!edge.IsLane)
            {
                continue;
            }

            var traffic = edge.Segment < segments.Length ? segments[edge.Segment] : SegmentFrame.Free;
            var full = (float)(traffic.Density * edge.Length / rules.JamSpacing);
            var share = (float)rules.CarShare[edge.Road];
            targetCars[edge.Index] = edge.Kind == EdgeKind.Lane ? full * share : 0;
            targetBikes[edge.Index] = edge.Kind == EdgeKind.BikeLane
                ? full * (float)rules.BikeLaneShare
                : network.CarriesBikes(edge) ? full * (1 - share) : 0;
            speedFactor[edge.Index] = (float)Math.Clamp(traffic.SpeedFactor, 0.05, 1);
        }

        foreach (var edge in edges.Where(e => !e.IsLane))
        {
            speedFactor[edge.Index] = speedFactor[edge.ToLane];
        }
    }

    // Who is where: every vehicle on the edge its front is on, and on the edge behind while its back is still there.
    private void Occupy()
    {
        foreach (var e in touched)
        {
            occupants[e].Clear();
        }

        touched.Clear();
        Array.Clear(carCount);
        Array.Clear(bikeCount);
        foreach (var m in movers)
        {
            Add(m.Edge, new Occupant(m.Position - m.Length, m.Position, m.Speed, m.Id, -1, false, 0, m.Length));
            if (m.Position < m.Length && m.PreviousEdge >= 0)
            {
                var before = edges[m.PreviousEdge].Length;
                Add(m.PreviousEdge, new Occupant(before + m.Position - m.Length, before + m.Position, m.Speed, m.Id, -1, false, 0, m.Length));
            }

            var lane = edges[m.Edge].IsLane ? m.Edge : edges[m.Edge].ToLane;
            if (m.Kind == DecorKind.Car)
            {
                carCount[lane]++;
            }
            else
            {
                bikeCount[lane]++;
            }
        }

        escorts.Clear();
        for (var v = 0; v < vans.Count; v++)
        {
            var van = vans[v];
            var ahead = new Dictionary<int, double>();
            escorts.Add(ahead);
            if (!van.OnStreet)
            {
                continue;
            }

            var half = van.Length / 2;
            foreach (var (edge, from, to) in van.Route.EdgesBetween(van.Distance - half, van.Distance + half))
            {
                Add(edge, new Occupant(from, to, van.Speed, -1, v, van.Parked, van.DepartsIn, van.Length));
            }

            // The stretch of its path just ahead, where traffic keeps in front of it: where its front is along each edge.
            var front = van.Distance + half;
            foreach (var (edge, start) in van.Route.PiecesBetween(front, front + rules.Junctions.Escort))
            {
                ahead.TryAdd(edge, front - start);
            }
        }

        foreach (var e in touched)
        {
            occupants[e].Sort((a, b) => a.Rear.CompareTo(b.Rear));
        }
    }

    private void Add(int edge, Occupant occupant)
    {
        var list = occupants[edge];
        if (list.Count == 0)
        {
            touched.Add(edge);
        }

        list.Add(occupant);
    }

    // Lanes where a van is about to stand at the kerb, or stands, for longer than it takes to squeeze past, and too
    // far out for a car (or a bicycle) to get by: traffic takes other ways until it has gone.
    private void Close()
    {
        Array.Clear(closedToCars);
        Array.Clear(closedToBikes);
        foreach (var van in vans)
        {
            if (!van.OnStreet || van.StopAt < 0 || van.StopEndsIn <= SqueezeTime(van.Length))
            {
                continue;
            }

            // Every lane it will stand on (a stop at a node spans the lanes either side), once it's near.
            var half = van.Length / 2;
            foreach (var (edge, _, _) in van.Route.EdgesBetween(van.StopAt - half, van.StopAt + half))
            {
                var lane = LaneOf(edge);
                if (van.StopAt - van.Distance > lane.Length + rules.Junctions.Escort)
                {
                    continue;
                }

                closedToCars[lane.Index] |= !Fits(van, lane, van.StopLateral, widestCar, out _);
                closedToBikes[lane.Index] |= !Fits(van, lane, van.StopLateral, BikeWidth, out _);
            }
        }
    }

    // A lane itself, or the lane a connector comes from.
    private Edge LaneOf(int edge) => edges[edge].IsLane ? edges[edge] : edges[edges[edge].FromLane];

    private bool IsClosed(int lane, DecorKind kind) => kind == DecorKind.Car ? closedToCars[lane] : closedToBikes[lane];

    // Whether a lane is closed to a vehicle: not to one already inside the closed stretch, which drives on out of it.
    private bool Closed(int lane, Mover m) => IsClosed(lane, m.Kind) && !IsClosed(LaneOf(m.Edge).Index, m.Kind);

    // Whether something this wide gets past a van standing pulled in by a lateral offset, with room to spare on both
    // sides, and how far from the lane's middle it then drives (positive to the right).
    private bool Fits(FeedVan van, Edge lane, float lateral, float width, out float passAt)
    {
        var away = lateral < 0 ? 1 : -1;
        var room = away > 0 ? lane.RoomRight : lane.RoomLeft;
        var gap = (float)rules.Junctions.SqueezeGap;
        var vanSide = (van.Width / 2) - Math.Abs(lateral);
        passAt = away * (vanSide + gap + (width / 2));
        return vanSide + gap + width + gap <= room;
    }

    // The connectors each van is on or will be on within a few seconds: traffic keeps off the paths crossing them.
    private void Reserve()
    {
        Array.Clear(reserved);
        for (var v = 0; v < vans.Count; v++)
        {
            var van = vans[v];
            if (!van.OnStreet)
            {
                continue;
            }

            var half = van.Length / 2;
            foreach (var (edge, _, _) in van.Route.EdgesBetween(van.Distance - half, Math.Max(van.Distance, van.DistanceAhead) + half))
            {
                if (!edges[edge].IsLane)
                {
                    reserved[edge] = v + 1;
                }
            }
        }
    }

    // Vehicles near the end of their lane choose where to go and ask to cross; the longest-waiting go first.
    private void Grant()
    {
        var junctions = rules.Junctions;
        var asking = new List<Mover>();
        foreach (var m in movers)
        {
            var edge = edges[m.Edge];
            if (!edge.IsLane || m.Granted || m.Leaving)
            {
                continue;
            }

            var driver = Driver(m);
            var look = junctions.Look + (m.Speed * m.Speed / (2 * driver.Brake));
            if (edge.Length - m.Position > look)
            {
                continue;
            }

            if (m.Next >= 0 && Closed(edges[m.Next].ToLane, m))
            {
                m.Next = -1;
            }

            if (m.Next < 0)
            {
                Choose(m);
                if (m.Next < 0)
                {
                    continue;
                }
            }

            if (m.AskedAt < 0)
            {
                m.AskedAt = Time;
            }

            if (HasRoom(edges[m.Next].ToLane, m))
            {
                asking.Add(m);
            }
        }

        foreach (var m in asking)
        {
            pendingSince[m.Next] = double.MaxValue;
            pendingPriority[m.Next] = int.MinValue;
        }

        foreach (var m in asking)
        {
            pendingSince[m.Next] = Math.Min(pendingSince[m.Next], m.AskedAt);
            pendingPriority[m.Next] = Math.Max(pendingPriority[m.Next], edges[m.Next].Priority);
        }

        asking.Sort((a, b) =>
        {
            var byTime = a.AskedAt.CompareTo(b.AskedAt);
            if (byTime != 0)
            {
                return byTime;
            }

            var byDistance = (edges[a.Edge].Length - a.Position).CompareTo(edges[b.Edge].Length - b.Position);
            return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
        });

        foreach (var m in asking)
        {
            var c = edges[m.Next];
            if (!Clear(m, c))
            {
                continue;
            }

            if (m.Held >= 0)
            {
                held[m.Held]--;
            }

            m.Granted = true;
            m.Held = c.Index;
            held[c.Index]++;
        }

        foreach (var m in asking)
        {
            pendingSince[m.Next] = double.MaxValue;
            pendingPriority[m.Next] = int.MinValue;
        }
    }

    private bool Clear(Mover m, Edge c)
    {
        foreach (var x in c.Crossings)
        {
            if (held[x] > 0 || (reserved[x] > 0 && !AheadOf(m, reserved[x] - 1)))
            {
                return false;
            }

            // A smaller road gives way to a busier one.
            if (pendingPriority[x] > c.Priority && pendingSince[x] < double.MaxValue)
            {
                return false;
            }
        }

        foreach (var x in c.Merges)
        {
            if (held[x] > 0 || (reserved[x] > 0 && !AheadOf(m, reserved[x] - 1)))
            {
                return false;
            }

            // Zipper: the approach that asked first goes first.
            if (pendingSince[x] < m.AskedAt - 1e-6)
            {
                return false;
            }
        }

        return true;
    }

    // Whether a vehicle is on a van's path just in front of it, where it keeps ahead of the van.
    private bool AheadOf(Mover m, int van) =>
        van < escorts.Count && vans[van].OnStreet && escorts[van].TryGetValue(m.Edge, out var start) && m.Position - m.Length > start;

    // Whether the start of a lane is clear enough to drive onto: a van parked at the kerb there can be squeezed past
    // where there's room beside it.
    private bool HasRoom(int lane, Mover m)
    {
        if (Closed(lane, m))
        {
            return false;
        }

        var room = m.Length + Driver(m).MinGap;
        foreach (var o in occupants[lane])
        {
            if (o.Van >= 0 && o.Parked && o.DepartsIn > SqueezeTime(o.Size) && Fits(vans[o.Van], edges[lane], vans[o.Van].Lateral, m.Width, out _))
            {
                continue;
            }

            return o.Rear > room;
        }

        return true;
    }

    // How long a vehicle takes to squeeze past a parked van, with a margin: a van leaving sooner is queued behind.
    private float SqueezeTime(float vanLength) => ((vanLength + 12) / (float)(rules.Junctions.Squeeze / 3.6)) + 2;

    // Where to go at the end of the lane: towards roads emptier than the feed asks for, or the nearest way out once the trip is done.
    private void Choose(Mover m)
    {
        var lane = edges[m.Edge];
        var bike = m.Kind == DecorKind.Bike;
        var options = lane.Next.Where(c => bike ? network.CarriesBikes(edges[c]) : !edges[c].BikesOnly).ToList();
        if (bike)
        {
            // A cyclist takes the bike lane where the road ahead has one.
            options = options.Where(c => edges[c].BikesOnly || !options.Any(o => edges[o].BikesOnly && edges[edges[o].ToLane].Segment == edges[edges[c].ToLane].Segment)).ToList();
        }

        // Not into a lane a parked van blocks, unless there's no other way.
        var open = options.Where(c => !Closed(edges[c].ToLane, m)).ToList();
        if (open.Count > 0)
        {
            options = open;
        }

        if (options.Count == 0)
        {
            m.Leaving = true;
            return;
        }

        if (m.Driven > m.Trip)
        {
            m.Next = options.OrderBy(c => Exit(edges[c], bike) < 0 ? float.MaxValue : Exit(edges[c], bike)).ThenBy(c => c).First();
            return;
        }

        var weights = options.Select(c =>
        {
            var to = edges[c].ToLane;
            var target = bike ? targetBikes[to] : targetCars[to];
            var count = bike ? bikeCount[to] : carCount[to];
            var per = Math.Max(1, edges[to].Length / 50);
            return new KeyValuePair<int, double>(c, 0.15 + Math.Max(0, (target - count) / per));
        }).ToList();
        m.Next = random.Weighted(weights);
    }

    private static float Exit(Edge edge, bool bike) => bike ? edge.BikeExit : edge.CarExit;

    private DriverRules Driver(Mover m) => m.Kind == DecorKind.Car ? rules.Cars : rules.Bikes;

    // The intelligent driver model, then along the lanes and across the junctions.
    private void Drive(float dt)
    {
        var junctions = rules.Junctions;
        var squeezeSpeed = (float)(junctions.Squeeze / 3.6);
        for (var i = 0; i < movers.Count; i++)
        {
            var m = movers[i];
            var driver = Driver(m);
            var edge = edges[m.Edge];
            var v = m.Speed;
            var desired = edge.Speed * m.Keen * speedFactor[m.Edge];
            if (driver.Speed > 0)
            {
                desired = Math.Min(desired, (float)(driver.Speed / 3.6) * m.Keen);
            }

            var accel = (float)driver.Accel;
            var (gap, leaderSpeed, squeeze, passAt) = Leader(m);
            var lateralTarget = m.Kind == DecorKind.Bike && edge.Kind != EdgeKind.BikeLane && edge.IsLane ? (float)driver.Kerb : 0;
            if (squeeze >= 0)
            {
                if (m.Kind == DecorKind.Car)
                {
                    desired = Math.Min(desired, squeezeSpeed);
                }

                lateralTarget = passAt > 0 ? Math.Max(lateralTarget, passAt) : Math.Min(lateralTarget, passAt);
            }

            // Keep ahead of a van coming up behind.
            for (var v2 = 0; v2 < vans.Count; v2++)
            {
                if (AheadOf(m, v2) && escorts[v2].TryGetValue(m.Edge, out var start))
                {
                    desired = Math.Max(desired, vans[v2].Speed + 2);
                    accel = Math.Max(accel, 2.5f);
                    var behind = m.Position - m.Length - start;
                    if (behind < 0.5f)
                    {
                        m.Position = Math.Min(edge.Length, (float)start + m.Length + 0.5f);
                        m.Speed = Math.Max(m.Speed, vans[v2].Speed);
                    }
                }
            }

            var a = Idm(v, desired, gap, leaderSpeed, driver, accel);
            var next = Math.Max(0, v + (a * dt));
            var moved = next <= 0 ? (v * v) / (2 * Math.Max(0.1f, -a)) : (v * dt) + (0.5f * a * dt * dt);
            moved = Math.Clamp(moved, 0, Math.Max(0, gap));
            m.Speed = next;
            m.Acceleration = a;
            m.Position += moved;
            m.Driven += moved;
            m.Lateral += (lateralTarget - m.Lateral) * Math.Min(1, dt * 1.5f);
            m.Still = next < 0.05f ? m.Still + dt : 0;
            m.Braking = m.Kind == DecorKind.Car && (a < -rules.BrakeLight || next < 0.3f);
            if (m.Kind == DecorKind.Bike)
            {
                m.Phase = (m.Phase + (moved / (float)rules.CrankTurn * MathF.Tau)) % MathF.Tau;
            }

            if (!Advance(m) || m.Still > junctions.Stuck)
            {
                Remove(i);
                i--;
            }
        }
    }

    private static float Idm(float v, float desired, float gap, float leaderSpeed, DriverRules driver, float accel)
    {
        var brake = (float)driver.Brake;
        var free = 1 - MathF.Pow(v / Math.Max(0.1f, desired), 4);
        if (gap >= float.MaxValue / 2)
        {
            return accel * free;
        }

        var wanted = (float)driver.MinGap + Math.Max(0, (v * (float)driver.Headway) + (v * (v - leaderSpeed) / (2 * MathF.Sqrt(accel * brake))));
        var a = accel * (free - ((wanted / Math.Max(0.05f, gap)) * (wanted / Math.Max(0.05f, gap))));
        return Math.Max(a, -3 * brake);
    }

    // The gap to whatever is ahead (a vehicle, a van, or the line where it waits to cross) and how fast that moves;
    // and a van parked at the kerb close ahead that this vehicle squeezes past, with where it passes it (−1 and 0
    // when none).
    private (float Gap, float Speed, int Squeeze, float PassAt) Leader(Mover m)
    {
        var gap = float.MaxValue;
        var speed = 0f;
        var squeeze = -1;
        var passAt = 0f;
        var edge = m.Edge;
        var offset = -m.Position;
        for (var step = 0; step < 4 && offset < Horizon; step++)
        {
            foreach (var o in occupants[edge])
            {
                if (o.Mover == m.Id)
                {
                    continue;
                }

                var toRear = offset + o.Rear;
                var toFront = offset + o.Front;
                if (o.Van >= 0)
                {
                    if (o.Parked && o.DepartsIn > SqueezeTime(o.Size) && Fits(vans[o.Van], LaneOf(edge), vans[o.Van].Lateral, m.Width, out var at))
                    {
                        if (toRear < 12 && toFront > -m.Length - 3)
                        {
                            squeeze = o.Van;
                            passAt = at;
                        }

                        continue;
                    }

                    if (toRear <= 0.01f)
                    {
                        // Beside it, or already past: don't brake for it.
                        continue;
                    }
                }
                else if (toRear <= 0.01f)
                {
                    continue;
                }

                if (toRear < gap)
                {
                    gap = toRear;
                    speed = o.Speed;
                }
            }

            if (gap < float.MaxValue)
            {
                break;
            }

            var e = edges[edge];
            int next;
            if (e.IsLane)
            {
                if (step > 0 || m.Leaving)
                {
                    break;
                }

                if (!m.Granted || m.Next < 0)
                {
                    if (e.Next.Count > 0)
                    {
                        gap = offset + e.Length - StopShort;
                        speed = 0;
                    }

                    break;
                }

                next = m.Next;
            }
            else
            {
                next = e.ToLane;
            }

            offset += e.Length;
            edge = next;
        }

        return (gap, speed, squeeze, passAt);
    }

    // Moves a vehicle on to the next edge when it runs past the end of its own; false when it has left the network.
    private bool Advance(Mover m)
    {
        while (m.Position > edges[m.Edge].Length)
        {
            var edge = edges[m.Edge];
            if (edge.IsLane)
            {
                var bike = m.Kind == DecorKind.Bike;
                if (m.Leaving || !edge.Next.Any(c => bike ? network.CarriesBikes(edges[c]) : !edges[c].BikesOnly))
                {
                    return false;
                }

                if (!m.Granted || m.Next < 0)
                {
                    m.Position = edge.Length;
                    m.Speed = 0;
                    break;
                }

                m.Position -= edge.Length;
                m.PreviousEdge = edge.Index;
                m.Edge = m.Next;
                m.Granted = false;
                m.Next = -1;
                m.AskedAt = -1;
            }
            else
            {
                m.Position -= edge.Length;
                m.PreviousEdge = edge.Index;
                m.Edge = edge.ToLane;
            }
        }

        if (m.Held >= 0 && m.Edge != m.Held && (m.PreviousEdge != m.Held || m.Position >= m.Length))
        {
            held[m.Held]--;
            m.Held = -1;
        }

        return true;
    }

    private void Remove(int index)
    {
        var m = movers[index];
        if (m.Held >= 0)
        {
            held[m.Held]--;
        }

        movers.RemoveAt(index);
    }

    // New vehicles where lanes come into the built area, at the rate the lane's density and speed make.
    private void Spawn()
    {
        foreach (var lane in network.CarSources)
        {
            nextCar[lane] = Arrive(lane, DecorKind.Car, targetCars[lane], nextCar[lane]);
        }

        foreach (var lane in network.BikeSources)
        {
            nextBike[lane] = Arrive(lane, DecorKind.Bike, targetBikes[lane], nextBike[lane]);
        }
    }

    private double Arrive(int laneIndex, DecorKind kind, float target, double due)
    {
        if (Time < due)
        {
            return due;
        }

        var lane = edges[laneIndex];
        var speed = lane.Speed * speedFactor[laneIndex];
        var rate = target / Math.Max(1, lane.Length) * speed;
        if (rate < 1e-4)
        {
            return Time + 5;
        }

        var mover = Make(kind, laneIndex, 0);
        mover.Position = mover.Length;
        if (IsClosed(laneIndex, kind) || !HasRoom(laneIndex, mover) || (occupants[laneIndex].Count > 0 && occupants[laneIndex][0].Rear < mover.Length * 2))
        {
            made--;
            return Time + 0.5;
        }

        var driver = Driver(mover);
        mover.Speed = Math.Min(speed, driver.Speed > 0 ? (float)(driver.Speed / 3.6) : speed) * 0.8f;
        movers.Add(mover);
        Add(laneIndex, new Occupant(0, mover.Length, mover.Speed, mover.Id, -1, false, 0, mover.Length));
        occupants[laneIndex].Sort((a, b) => a.Rear.CompareTo(b.Rear));
        return Time + (-Math.Log(1 - (random.NextDouble() * 0.999)) / rate);
    }

    // A lane's share of vehicles at the start: spread along it, moving.
    private void Fill(Edge lane, DecorKind kind, float target)
    {
        var count = (int)Math.Floor(target + random.NextDouble());
        if (count <= 0)
        {
            return;
        }

        var slot = lane.Length / count;
        for (var k = 0; k < count; k++)
        {
            var mover = Make(kind, lane.Index, 0);
            if (slot < mover.Length + Driver(mover).MinGap + 1)
            {
                made--;
                break;
            }

            mover.Position = Math.Min(lane.Length, (k * slot) + mover.Length + (float)(random.NextDouble() * (slot - mover.Length - Driver(mover).MinGap)));
            var driver = Driver(mover);
            var speed = lane.Speed * speedFactor[lane.Index];
            mover.Speed = Math.Min(speed, driver.Speed > 0 ? (float)(driver.Speed / 3.6) : speed) * 0.7f;
            mover.Driven = (float)(random.NextDouble() * mover.Trip);
            movers.Add(mover);
        }
    }

    private Mover Make(DecorKind kind, int lane, float position)
    {
        var colours = rules.Colours;
        var driver = kind == DecorKind.Car ? rules.Cars : rules.Bikes;
        var keen = (float)(1 + (driver.Spread * ((random.NextDouble() * 2) - 1)));
        var trip = random.Range(driver.Trip.Min, driver.Trip.Max);
        if (kind == DecorKind.Car)
        {
            var pick = random.NextDouble() * modelWeight;
            var model = 0;
            for (; model < rules.Models.Count - 1; model++)
            {
                pick -= rules.Models[model].Weight;
                if (pick < 0)
                {
                    break;
                }
            }

            var shape = rules.Models[model];
            return new Mover(made++, kind)
            {
                Model = model,
                Length = (float)shape.Length,
                Width = (float)shape.Width,
                Paint = random.Between(0, colours.Paints.Count - 1),
                Keen = keen,
                Trip = trip,
                Edge = lane,
                Position = position,
            };
        }

        return new Mover(made++, kind)
        {
            Length = BikeLength,
            Width = BikeWidth,
            Paint = random.Between(0, colours.Bikes.Count - 1),
            Clothes = (random.Between(0, colours.Shirts.Count - 1), random.Between(0, colours.Trousers.Count - 1), random.Between(0, colours.Skins.Count - 1), random.Between(0, colours.Hairs.Count - 1)),
            Keen = keen,
            Trip = trip,
            Edge = lane,
            Position = position,
            Lateral = network.CarriesBikes(edges[lane]) && edges[lane].Kind == EdgeKind.Lane ? (float)driver.Kerb : 0,
            Phase = random.Range(0, MathF.Tau),
        };
    }

    // Something taking up part of an edge: a mover (by id) or a van (by index), from its back to its front.
    // Size is the whole vehicle's length, though only part of it may be on this edge.
    private readonly record struct Occupant(float Rear, float Front, float Speed, int Mover, int Van, bool Parked, float DepartsIn, float Size);
}
