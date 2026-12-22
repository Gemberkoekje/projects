namespace GemberMarket.StreetLife.Tests;

/// <summary>Everybody gives way to a vehicle whose drive is fixed beforehand, as the film's van is.</summary>
public sealed class ScriptedVehicleTests
{
    private const float Half = 3;
    private const double End = 150;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NobodyTouchesAVanThatDrivesThroughTown(int seed)
    {
        var network = Towns.Network("region", new Vector2(300, 100), 420);
        var (van, stops) = Drive(network, (ulong)seed);
        var life = TownLife.Around(network, Towns.Rules, _ => -1, [van], (ulong)seed, 0, End);

        Assert.Empty(life.InTheWay);
        Assert.True(stops > 0, "the van doesn't stop");
        var met = 0;
        for (var time = 0.0; time < End; time += 0.25)
        {
            var pose = van.At(time);
            foreach (var who in life.Travellers)
            {
                if (who.TryPose(time, out var other) && Vector2.Distance(other.At, pose.Front) < 40)
                {
                    met++;
                    Assert.True(pose.DistanceTo(other.At) > pose.HalfWidth + (who.HalfWidth * 0.8f), $"a {who.Kind} is {pose.DistanceTo(other.At):0.0} m from the van's middle at {time:0.0} s");
                }
            }
        }

        Assert.True(met > 500, $"only {met} moments with anybody near the van");
    }

    // A van that goes by the lanes at a steady pace, slower round the corners, and stops in the road for a while.
    private static (ScriptedMover Van, int Stops) Drive(StreetNetwork network, ulong seed)
    {
        var dice = new Dice(seed);
        var way = network.Ways.Where(w => w is { Kind: WayKind.Lane, Length: > 40, Rank: 1 }).OrderBy(w => Vector2.Distance(w.Line.PointAt(0), new Vector2(300, 100))).ElementAt((int)(dice.Next() * 30));
        var points = new List<Vector2>();
        var speeds = new List<float>();
        while (speeds.Count < 1500)
        {
            for (var at = 0; at < way.Length; at++)
            {
                points.Add(way.Line.PointAt(at));
                speeds.Add(Math.Min(way.SpeedAt(at), 7) * 0.8f);
            }

            var on = way.Next.Where(w => w.Kind == WayKind.Lane || (w.Kind == WayKind.Turn && w.Next[0].Next.Any(t => t.Kind == WayKind.Turn))).ToList();
            way = on[(int)(dice.Next() * on.Count)];
        }

        var line = new WayLine(points);
        var driven = new List<float> { 10 };
        var stops = 0;
        for (var time = 0.0; time < End + 20; time += TownLife.Step)
        {
            var stopped = time is > 60 and < 80;
            stops += stopped ? 1 : 0;
            driven.Add(driven[^1] + (stopped ? 0 : speeds[(int)driven[^1]] * (float)TownLife.Step));
        }

        return (new ScriptedMover(
            time =>
            {
                var at = driven[Math.Clamp((int)Math.Round(time / TownLife.Step), 0, driven.Count - 1)];
                return new ScriptedPose(true, line.PointAt(at - Half), line.PointAt(at + Half), 1, 5, 0);
            },
            false), stops);
    }
}
