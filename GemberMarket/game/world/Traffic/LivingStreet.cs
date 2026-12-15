using GemberMarket.Core.Content;
using GemberMarket.Core.Visual;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// The living street (W3): the scripted feed's vans on their way through the neighbourhood with their deliveries,
/// and the decorative cars, cyclists and pedestrians around them, as busy as the feed's segment densities say.
/// Time runs in fixed steps from a reset, so the same times always show the same street (golden rule 4 for
/// decoration: screenshots and captures repeat exactly). The feed is the truth for the vans (golden rule 2).
/// </summary>
internal sealed class LivingStreet
{
    private readonly ScriptedFeed feed;
    private readonly FrameBuffer frame;
    private readonly FrameBuffer opening;
    private readonly TrafficSim traffic;
    private readonly Pedestrians pedestrians;
    private readonly DecorRenderer renderer;
    private readonly VanView[] vans;
    private readonly FeedVan[] feedVans;
    private readonly List<DeliveryView> deliveries = [];
    private readonly LivingStreetRules rules;
    private readonly TrafficRules trafficRules;
    private readonly string seed;
    private readonly double step;
    private readonly List<(Vector2 Position, Vector2 Facing, float Phase, (int Shirt, int Trousers, int Skin, int Hair) Clothes)> extras = [];
    private StableRandom walking;

    /// <summary>Builds the street's traffic and vans for a feed over the neighbourhood the world built.</summary>
    /// <exception cref="InvalidDataException">A feed vehicle's livery has no model in world/street.json.</exception>
    public LivingStreet(Node3D parent, WorldParts world, ScriptedFeed feed, FeedScript script)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(script);
        var started = Time.GetTicksMsec();
        this.feed = feed;
        var kit = world.Kit;
        rules = kit.Street;
        trafficRules = kit.Traffic;
        seed = $"{feed.Id}";
        step = trafficRules.Step;
        frame = feed.CreateBuffer();
        opening = feed.CreateBuffer();
        feed.Fill(opening, feed.Start);
        var root = new Node3D { Name = "Living street" };
        parent.AddChild(root);

        var network = LaneNetwork.Build(world.Selection, kit.Streets, trafficRules);
        traffic = new TrafficSim(network, trafficRules, seed);
        pedestrians = Pedestrians.Build(world.Selection, kit.Streets, trafficRules, world.Bridges, seed);
        var palette = new DecorPalette(trafficRules.Colours, rules.Delivery);
        renderer = new DecorRenderer(root, trafficRules, palette, Polygons.Bounds(world.Selection.Region));
        walking = StableRandom.For(seed, 0, "walking");

        var doors = world.StoreDoors;
        vans = new VanView[feed.Vehicles.Count];
        feedVans = new FeedVan[feed.Vehicles.Count];
        for (var i = 0; i < feed.Vehicles.Count; i++)
        {
            var info = feed.Vehicles[i];
            var vehicle = script.Vehicles.First(v => v.Id == info.Id);
            if (!rules.Liveries.TryGetValue(info.Livery, out var modelId))
            {
                throw new InvalidDataException($"Feed '{feed.Id}': vehicle '{info.Id}' wears livery '{info.Livery}', which world/{KitLoader.StreetFile} gives no model.");
            }

            var route = FeedRoute.Build(vehicle, world.Selection.Map, network, kit.Streets, rules.Delivery, doors.Select(d => d.Position).ToList());
            var view = new VanView(root, route, world.Models.Instance(modelId), rules.Delivery, rules.Pace);
            vans[i] = view;
            feedVans[i] = new FeedVan(route, view.Length, view.Width);
            if (view.DoorWindows().Any())
            {
                deliveries.Add(new DeliveryView(root, view, world.Models, rules.Delivery, doors, (float)trafficRules.Pedestrians.Stride));
            }
        }

        GD.Print(
            $"GemberMarket street: feed '{feed.Id}' with {vans.Length} vehicle(s); {network.Edges.Count(e => e.IsLane)} lanes, "
            + $"{network.Edges.Count(e => !e.IsLane)} connectors, {network.CarSources.Count} car and {network.BikeSources.Count} bike entries "
            + $"in {Time.GetTicksMsec() - started} ms.");
    }

    /// <summary>The street's time, in seconds of the day.</summary>
    public double Now => traffic.Time;

    /// <summary>The street's rules (world/street.json).</summary>
    public LivingStreetRules Rules => rules;

    /// <summary>
    /// How many cars and cyclists and how many people on foot are out now, and how many vehicles were taken off since
    /// the last reset: for standing still too long, or because a feed van caught up with them (both safety nets).
    /// </summary>
    public (int Movers, int Walkers, int Stuck, int RunInto) Counts => (traffic.Movers.Count, pedestrians.Walkers.Count, traffic.Stuck, traffic.RunInto);

    /// <summary>Starts the street afresh: traffic from its densities a warm-up before <paramref name="time"/>, then run to it.</summary>
    public void Reset(double time)
    {
        var from = time - rules.WarmUp;
        Fill(from);
        Update(from);
        traffic.Reset(from, frame);
        pedestrians.Reset();
        walking = StableRandom.For(seed, 0, "walking");
        RunTo(time);
    }

    /// <summary>Runs the street on to a time, in fixed steps (the last one shorter if need be).</summary>
    public void RunTo(double time)
    {
        while (traffic.Time < time - 1e-9)
        {
            var dt = Math.Min(step, time - traffic.Time);
            var next = traffic.Time + dt;
            Fill(next);
            Update(next);
            traffic.Step(dt, frame, feedVans);
            pedestrians.Step((float)dt, walking);
        }
    }

    /// <summary>Puts everything where it is now: the vans, their deliveries and the decorative traffic.</summary>
    public void Draw()
    {
        var now = traffic.Time;
        Fill(now);
        var script = ScriptTime(now);
        extras.Clear();
        for (var i = 0; i < vans.Length; i++)
        {
            vans[i].Show(script, frame.Vehicles[i]);
        }

        foreach (var delivery in deliveries)
        {
            delivery.Show(script);
            extras.AddRange(delivery.Crew);
        }

        renderer.Draw(traffic, pedestrians.Walkers, extras);
    }

    /// <summary>Where a feed vehicle is (a little ahead in time if asked), on the ground, if it is on the street then.</summary>
    public bool TryGetVehicle(string id, double ahead, out Vector3 position)
    {
        position = Vector3.Zero;
        var index = Array.FindIndex(vans, v => v.Route.Id == id);
        if (index < 0)
        {
            return false;
        }

        var route = vans[index].Route;
        var time = ScriptTime(traffic.Time + ahead);
        time = Math.Clamp(time, route.Start, route.End);
        var distance = route.DistanceAt(time);
        var (point, _) = route.PoseAt(distance, route.LateralAt(distance));
        position = new Vector3(point.X, 0, point.Y);
        var now = ScriptTime(traffic.Time);
        return now >= route.Start && now <= route.End;
    }

    /// <summary>Whether the feed has a vehicle with this id.</summary>
    public bool HasVehicle(string id) => vans.Any(v => v.Route.Id == id);

    // The frame buffer at a street time. Before the feed starts, the street warms up with the feed's first densities.
    private void Fill(double time)
    {
        feed.Fill(frame, time);
        if (time < feed.Start)
        {
            opening.Segments.CopyTo(frame.Segments);
        }
    }

    // The feed's own time for a street time: the script repeats when it loops.
    private double ScriptTime(double time)
    {
        var period = feed.End - feed.Start;
        if (!feed.Loop || period <= 0 || time < feed.Start)
        {
            return time;
        }

        return feed.Start + ((time - feed.Start) % period);
    }

    // The vans as the traffic sees them at a street time.
    private void Update(double time)
    {
        var script = ScriptTime(time);
        var reach = trafficRules.Junctions.VanReach;
        var pull = rules.Delivery.PullOver;
        for (var i = 0; i < feedVans.Length; i++)
        {
            var van = feedVans[i];
            var route = van.Route;
            van.OnStreet = frame.Vehicles[i].OnMap;
            van.Distance = route.DistanceAt(script);
            van.Speed = (float)route.SpeedAt(script);
            van.DistanceAhead = route.DistanceAt(Math.Min(route.End, script + reach));
            van.Lateral = route.LateralAt(van.Distance);
            van.DepartsIn = (float)(route.NextDeparture(script) - script);
            van.Parked = van.Speed < 0.05f && Math.Abs(van.Lateral) > 0.6 * pull;
            if (route.TryNextStop(script, out var stopAt, out var until))
            {
                van.StopAt = stopAt;
                van.StopEndsIn = (float)(until - script);
                van.StopLateral = route.LateralAt(stopAt);
            }
            else
            {
                van.StopAt = -1;
                van.StopEndsIn = 0;
                van.StopLateral = 0;
            }
        }
    }
}
