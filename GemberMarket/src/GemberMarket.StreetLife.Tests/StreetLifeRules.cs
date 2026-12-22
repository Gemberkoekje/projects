using System.Collections.Concurrent;

namespace GemberMarket.StreetLife.Tests;

/// <summary>What has to be true of the street life of every map; one class per map, so that they run at the same time.</summary>
public abstract class StreetLifeRules(string map)
{
    private const double Seconds = 180;
    private static readonly ConcurrentDictionary<string, Lazy<TownLife>> Lives = new();

    [Fact]
    public void NobodyDrivesFasterThanTheMaximum()
    {
        foreach (var (who, time, pose) in Poses(0.5))
        {
            if (who.Kind != TravellerKind.Walker)
            {
                Assert.True(pose.Speed <= pose.Way.MaximumSpeed + 0.05, $"{who.Kind} drives {pose.Speed * 3.6:0.0} km/h where {pose.Way.MaximumSpeed * 3.6:0} is the maximum, at {time:0.0} s");
            }
        }
    }

    [Fact]
    public void NobodyDrivesThroughAnother()
    {
        var problems = new List<string>();
        foreach (var moment in Poses(0.7).GroupBy(p => p.Time))
        {
            var here = moment.ToList();
            var near = here.GroupBy(p => Cell(p.Pose.At)).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var a in here)
            {
                var (x, y) = Cell(a.Pose.At);
                for (var i = 0; i < 9; i++)
                {
                    foreach (var b in near.GetValueOrDefault((x + (i % 3) - 1, y + (i / 3) - 1), []))
                    {
                        if (a.Who.Key < b.Who.Key && Overlap(a.Who, a.Pose, b.Who, b.Pose))
                        {
                            problems.Add($"{a.Who.Kind} on {Name(a.Pose)} and {b.Who.Kind} on {Name(b.Pose)} at {moment.Key:0.0} s, {a.Pose.At}");
                        }
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, $"{problems.Count}:\n" + string.Join('\n', problems.Take(40)));
    }

    /// <summary>
    /// At the busiest junctions, those with five or six roads or with another right behind them, somebody may have to
    /// wait for longer than a minute now and then; anywhere else that means that they wait for each other.
    /// </summary>
    [Fact]
    public void TrafficKeepsMoving()
    {
        var drivers = Life().Travellers.Where(t => t.Kind != TravellerKind.Walker).ToList();
        var stuck = new List<string>();
        foreach (var who in drivers)
        {
            var (from, to) = who.Seen;
            for (var time = from; time + 60 < to; time += 10)
            {
                if (who.TryPose(time, out var then) && who.TryPose(time + 60, out var later) && later.Distance - then.Distance < 3)
                {
                    stuck.Add($"{who.Kind} on {Name(then)} from {time:0} s at {then.At}");
                    break;
                }
            }
        }

        Assert.True(stuck.Count <= drivers.Count * 0.002, $"{stuck.Count} of {drivers.Count} stand still for a minute:\n" + string.Join('\n', stuck.Take(40)));
    }

    [Fact]
    public void TrafficBrakesAndTurnsGently()
    {
        var hard = 0;
        var all = 0;
        foreach (var (who, _, pose) in Poses(0.5).Where(p => p.Who.Kind != TravellerKind.Walker))
        {
            all++;
            hard += pose.Acceleration < -4.5f || (pose.Speed * pose.Speed * Math.Abs(pose.Bend)) > 3.2f ? 1 : 0;
        }

        Assert.True(hard < all * 0.004, $"{hard} of {all} moments with hard braking or too fast a bend");
    }

    [Fact]
    public void EverybodyMovesSmoothly()
    {
        foreach (var who in Life().Travellers.Where((_, i) => i % 7 == 0))
        {
            var (from, _) = who.Seen;
            var before = default(TravellerPose);
            for (var i = 0; i < 1200; i++)
            {
                if (!who.TryPose(from + (i / 30.0), out var pose))
                {
                    break;
                }

                if (i > 0)
                {
                    Assert.True(Vector2.Distance(before.At, pose.At) < (Math.Max(pose.Speed, before.Speed) / 30 * 1.6f) + 0.03f, $"{who.Kind} jumps {Vector2.Distance(before.At, pose.At):0.00} m on {Name(pose)} at {pose.Speed:0.0} m/s");
                    var turned = Math.Abs(MathF.Atan2((before.Forward.X * pose.Forward.Y) - (before.Forward.Y * pose.Forward.X), Vector2.Dot(before.Forward, pose.Forward)));
                    Assert.True(turned < (who.Kind == TravellerKind.Walker ? 0.7f : 0.35f), $"{who.Kind} spins {turned:0.00} rad on {Name(pose)}");
                }

                before = pose;
            }
        }
    }

    private TownLife Life() => Lives.GetOrAdd(map, id => new Lazy<TownLife>(() =>
    {
        var life = Towns.Life(id, 1);
        life.AdvanceTo(Seconds);
        return life;
    })).Value;

    private IEnumerable<(Traveller Who, double Time, TravellerPose Pose)> Poses(double every)
    {
        var life = Life();
        for (var time = 0.05; time < life.Time; time += every)
        {
            foreach (var who in life.Travellers)
            {
                if (who.TryPose(time, out var pose))
                {
                    yield return (who, time, pose);
                }
            }
        }
    }

    private static (int X, int Y) Cell(Vector2 at) => ((int)MathF.Floor(at.X / 6), (int)MathF.Floor(at.Y / 6));

    // Two rectangles overlap when no side of either separates them.
    private static bool Overlap(Traveller a, TravellerPose at, Traveller b, TravellerPose bt)
    {
        if (a.Kind == TravellerKind.Walker && b.Kind == TravellerKind.Walker)
        {
            return false;
        }

        var gap = bt.At - at.At;
        foreach (var axis in new[] { at.Forward, WayLine.Right(at.Forward), bt.Forward, WayLine.Right(bt.Forward) })
        {
            if (Math.Abs(Vector2.Dot(gap, axis)) > Reach(a, at, axis) + Reach(b, bt, axis))
            {
                return false;
            }
        }

        return true;
    }

    private static float Reach(Traveller who, TravellerPose pose, Vector2 axis) =>
        (Math.Abs(Vector2.Dot(pose.Forward, axis)) * who.Length / 2) + (Math.Abs(Vector2.Dot(WayLine.Right(pose.Forward), axis)) * who.HalfWidth);

    private string Name(TravellerPose pose) =>
        $"{pose.Way.Kind} {(pose.Way.Segment >= 0 ? Towns.Network(map).Map.Segment(pose.Way.Segment).Id : $"junction {pose.Way.Junction} {pose.Way.Arms}")} {pose.Along:0.0}/{pose.Way.Length:0.0}";
}

/// <summary>The village's street life.</summary>
public sealed class VillageLifeTests() : StreetLifeRules("village");

/// <summary>The town's street life, on the game's own map.</summary>
public sealed class CentrumLifeTests() : StreetLifeRules("region");

/// <summary>The city's street life.</summary>
public sealed class CityLifeTests() : StreetLifeRules("city");

/// <summary>The street life of Noordijk, a village on the tour (Q66).</summary>
public sealed class NoordijkLifeTests() : StreetLifeRules("noordijk");

/// <summary>The street life round the outlet centre.</summary>
public sealed class OutletLifeTests() : StreetLifeRules("outlet");

/// <summary>The street life of Zeeduin, by the sea.</summary>
public sealed class ZeeduinLifeTests() : StreetLifeRules("zeeduin");

/// <summary>The street life of Gembermond, a city with a harbour.</summary>
public sealed class GembermondLifeTests() : StreetLifeRules("gembermond");

/// <summary>The street life of Hoge Dijk, a village along a dike.</summary>
public sealed class HogeDijkLifeTests() : StreetLifeRules("hogedijk");
