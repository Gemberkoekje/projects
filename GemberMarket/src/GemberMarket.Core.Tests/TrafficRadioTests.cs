using GemberMarket.Core.Staff;
using GemberMarket.Core.Traffic;
using static GemberMarket.Core.Tests.TrafficTestWorld;

namespace GemberMarket.Core.Tests;

/// <summary>The news radio and the hourly advisory (BUILD_BRIEF §6.4, designer's answer to Q4).</summary>
public sealed class TrafficRadioTests
{
    private readonly TrafficTestWorld world = Create(Fork(), (map, content) =>
        [Incident.Accident(map, content.Balance.Traffic, "crash", map.SegmentIndexOf("main-2"), At("08:07"), At("09:20"))]);

    [Fact]
    public void TheNewsAirsEveryQuarterAndTheAdvisoryEveryHour()
    {
        Assert.Equal(At("08:15"), world.Radio.NextAiring(At("08:07"), RadioStation.News));
        Assert.Equal(At("08:30"), world.Radio.NextAiring(At("08:15"), RadioStation.News));
        Assert.Equal(At("09:00"), world.Radio.NextAiring(At("08:07"), RadioStation.Music));
        Assert.Equal(At("10:00"), world.Radio.NextAiring(At("09:00"), RadioStation.Music));
    }

    [Fact]
    public void AnAccidentAt0807ReachesTheNewsAt0815AndTheMusicStationAt0900()
    {
        var news = world.Radio.Bulletin(At("08:15"), RadioStation.News);
        var music = world.Radio.Bulletin(At("09:00"), RadioStation.Music);

        Assert.Equal(At("08:15"), world.Radio.FirstAired(world.Model.Incidents[0]));
        Assert.Equal(RadioItemKind.Started, Assert.Single(news.Items).Kind);
        Assert.Equal("Radio 08:15: accident on Main", news.Text);
        Assert.Contains(music.Items, i => i.Kind == RadioItemKind.Active && i.Incident == 0);
    }

    [Fact]
    public void AQuarterWithNothingNewIsQuiet()
    {
        var bulletin = world.Radio.Bulletin(At("08:30"), RadioStation.News);

        Assert.Empty(bulletin.Items);
        Assert.False(bulletin.IsAdvisory);
        Assert.Equal("Radio 08:30: no traffic news", bulletin.Text);
    }

    [Fact]
    public void TheNewsReportsAnAccidentClearing()
    {
        var bulletin = world.Radio.Bulletin(At("09:30"), RadioStation.News);

        Assert.Equal(RadioItemKind.Cleared, Assert.Single(bulletin.Items).Kind);
        Assert.Equal("Radio 09:30: Main is clear again", bulletin.Text);
    }

    [Fact]
    public void TheAdvisoryReportsJamsButNotQueuesAnIncidentExplains()
    {
        var before = world.Radio.Bulletin(At("08:00"), RadioStation.Music);
        var during = world.Radio.Bulletin(At("09:00"), RadioStation.Music);

        var jam = Assert.Single(before.Items);
        Assert.Equal(RadioItemKind.Jam, jam.Kind);
        Assert.Equal("Main", jam.Road);
        Assert.Equal([world.Segment("main-1"), world.Segment("main-2")], jam.Segments);
        Assert.DoesNotContain(during.Items, i => i.Kind == RadioItemKind.Jam);
    }

    [Fact]
    public void HearingTheNewsMakesAnIncidentKnown()
    {
        var vet = world.Driver("vet").Knowledge;
        var version = vet.Version;

        Assert.True(world.Radio.Hear(world.Radio.Bulletin(At("08:15"), RadioStation.News), vet));

        Assert.Equal(IncidentAwareness.Active, vet.Awareness(0));
        Assert.True(vet.Version > version);
        Assert.False(world.Radio.Hear(world.Radio.Bulletin(At("08:15"), RadioStation.News), vet));
    }

    [Fact]
    public void AnAdvisoryThatLeavesAKnownIncidentOutMeansItHasCleared()
    {
        var rookie = world.Driver("rookie").Knowledge;
        world.Radio.Hear(world.Radio.Bulletin(At("09:00"), RadioStation.Music), rookie);
        Assert.Equal(IncidentAwareness.Active, rookie.Awareness(0));

        world.Radio.Hear(world.Radio.Bulletin(At("10:00"), RadioStation.Music), rookie);

        Assert.Equal(IncidentAwareness.Cleared, rookie.Awareness(0));
    }

    [Fact]
    public void ForeseeableIncidentsAreOnTheRadioFromTheirAnnouncement()
    {
        var works = Incident.Announced(world.Map, world.Content.Balance.Traffic, "works", IncidentKind.Roadworks, [world.Segment("lead")], At("10:00"), At("12:00"), At("06:00"));

        Assert.Equal(At("06:00"), world.Radio.FirstAired(works));
    }
}
