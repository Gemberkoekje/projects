namespace GemberMarket.StreetLife.Tests;

public sealed class TownLifeTests
{
    [Fact]
    public void PeopleCrossTheRoadAndCarsTakeTurns()
    {
        var life = Towns.Life("region", 1);
        life.AdvanceTo(30.2);
        var kinds = life.Travellers.Select(t => t.TryPose(30, out var pose) ? pose.Way.Kind : WayKind.None).ToHashSet();
        Assert.Superset(new HashSet<WayKind> { WayKind.Lane, WayKind.Turn, WayKind.BikeLane, WayKind.BikeTurn, WayKind.Pavement, WayKind.Corner, WayKind.Crossing }, kinds);
    }

    /// <summary>The country between the places has a road or two that lead off the map, and they carry traffic all the same.</summary>
    [Theory]
    [InlineData("old-river")]
    [InlineData("wood")]
    [InlineData("motorway")]
    [InlineData("bulb-fields")]
    [InlineData("dunes")]
    [InlineData("level-crossing")]
    [InlineData("big-river")]
    public void ARoadThroughTheCountryHasTraffic(string map)
    {
        var life = Towns.Life(map, 1);
        life.AdvanceTo(60.2);
        foreach (var time in new[] { 5.0, 60.0 })
        {
            var speeds = life.Travellers.Where(t => t.Kind == TravellerKind.Car).Select(t => t.TryPose(time, out var pose) ? pose.Speed : -1).Where(s => s >= 0).ToList();
            Assert.True(speeds.Count >= 5, $"{speeds.Count} cars at {time} s");
            Assert.True(speeds.Average() > 8, $"cars drive {speeds.Average():0.0} m/s at {time} s");
        }
    }

    /// <summary>A town is watched for longer than a film, so nothing may lock up or silt up after a while.</summary>
    [Theory]
    [InlineData("region", 1)]
    [InlineData("region", 2)]
    [InlineData("city", 1)]
    [InlineData("city", 2)]
    public void TrafficStillFlowsAfterTenMinutes(string map, int seed)
    {
        var network = map == "region" ? Towns.Network(map, new Vector2(270, 300), 950) : Towns.Network(map);
        var life = new TownLife(network, Towns.Rules, _ => -1, [], (ulong)seed, 0, new HashSet<ulong>());
        var twoMinutesAgo = new Dictionary<ulong, double>();
        var minuteAgo = new Dictionary<ulong, double>();
        var speeds = new List<double>();
        for (var time = 60; time <= 600; time += 60)
        {
            life.AdvanceTo(time + 0.2);
            var here = life.Travellers
                .Where(t => t.Kind != TravellerKind.Walker)
                .Select(t => (Who: t, Here: t.TryPose(time, out var pose), Pose: pose))
                .Where(t => t.Here)
                .ToList();
            var stuck = here.Where(t => twoMinutesAgo.TryGetValue(t.Who.Key, out var then) && t.Pose.Distance - then < 3).ToList();
            Assert.True(stuck.Count <= here.Count * 0.005, $"{stuck.Count} of {here.Count} haven't moved for two minutes at {time} s: {string.Join("; ", stuck.Select(t => $"{t.Who.Kind} {t.Pose.At}"))}");
            speeds.Add(here.Where(t => t.Who.Kind == TravellerKind.Car).Average(t => t.Pose.Speed));
            twoMinutesAgo = minuteAgo;
            minuteAgo = here.ToDictionary(t => t.Who.Key, t => t.Pose.Distance);
            life.Forget(time - 1);
        }

        Assert.True(speeds[^3..].Average() > speeds[1] * 0.75, $"cars drive {string.Join(", ", speeds.Select(s => $"{s:0.0}"))} m/s, minute by minute");
    }

    [Fact]
    public void TheSameSeedLivesTheSameLife()
    {
        var one = Towns.Life("village", 7);
        var same = Towns.Life("village", 7);
        var other = Towns.Life("village", 8);
        foreach (var life in new[] { one, same, other })
        {
            life.AdvanceTo(40);
        }

        Assert.Equal(Snapshot(one, 33.3), Snapshot(same, 33.3));
        Assert.NotEqual(Snapshot(one, 33.3), Snapshot(other, 33.3));
    }

    [Fact]
    public void ForgettingThePastChangesNothingAfterIt()
    {
        var kept = Towns.Life("village", 3);
        var forgot = Towns.Life("village", 3);
        kept.AdvanceTo(120);
        for (var time = 10; time <= 120; time += 10)
        {
            forgot.AdvanceTo(time);
            forgot.Forget(time - 5);
        }

        Assert.Equal(Snapshot(kept, 118.25), Snapshot(forgot, 118.25));
        Assert.All(forgot.Travellers, t => Assert.True(t.Seen.To - t.Seen.From < 16));
    }

    private static List<(ulong, Vector2)> Snapshot(TownLife life, double time) =>
        life.Travellers.Where(t => t.TryPose(time, out _)).Select(t => (t.Key, t.TryPose(time, out var pose) ? pose.At : default)).OrderBy(t => t.Key).ToList();
}
