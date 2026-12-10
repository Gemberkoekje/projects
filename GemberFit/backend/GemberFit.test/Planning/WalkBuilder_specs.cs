using static GemberFit.test.TestHelpers.PlanFixtures;

namespace GemberFit.test.Planning;

public sealed class WalkBuilder_specs
{
    private static IEnumerable<(WalkPace Pace, int Minutes)> Stretches(PlannedWalk walk)
        => walk.Stretches.Select(stretch => (stretch.Pace, stretch.Seconds / 60));

    [Test]
    public void twenty_minutes_is_3_easy_then_three_times_2_brisk_and_3_easy_with_the_last_easy_5()
    {
        Stretches(WalkBuilder.Walk(Numbers, 20)).Should().Equal(
            (WalkPace.Easy, 3),
            (WalkPace.Brisk, 2),
            (WalkPace.Easy, 3),
            (WalkPace.Brisk, 2),
            (WalkPace.Easy, 3),
            (WalkPace.Brisk, 2),
            (WalkPace.Easy, 5));
    }

    [Test]
    public void eleven_minutes_has_one_brisk_stretch()
    {
        Stretches(WalkBuilder.Walk(Numbers, 11)).Should().Equal((WalkPace.Easy, 3), (WalkPace.Brisk, 2), (WalkPace.Easy, 6));
    }

    [Test]
    public void a_walk_under_11_minutes_is_easy_all_the_way()
    {
        Stretches(WalkBuilder.Walk(Numbers, 10)).Should().Equal((WalkPace.Easy, 10));
    }

    [TestCase(10)]
    [TestCase(13)]
    [TestCase(18)]
    [TestCase(27)]
    [TestCase(60)]
    public void the_stretches_add_up_to_the_walk_and_the_last_easy_one_is_at_least_3_minutes(int minutes)
    {
        var walk = WalkBuilder.Walk(Numbers, minutes);

        walk.Should().BeEquivalentTo(new { Variant = SessionVariant.Walk, Minutes = minutes, Seconds = minutes * 60 });
        walk.Stretches.Sum(stretch => stretch.Seconds).Should().Be(minutes * 60);
        walk.Stretches[^1].Should().Match<WalkStretch>(stretch => stretch.Pace == WalkPace.Easy && stretch.Seconds >= 180);
    }

    [Test]
    public void the_lighter_walk_is_10_minutes_easy()
    {
        var lighter = WalkBuilder.Lighter(Numbers);

        lighter.Should().BeEquivalentTo(new { Variant = SessionVariant.LighterWalk, Minutes = 10, Seconds = 600 });
        Stretches(lighter).Should().Equal((WalkPace.Easy, 10));
    }
}
