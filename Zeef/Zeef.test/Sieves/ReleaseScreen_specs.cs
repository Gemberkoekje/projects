using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Sieves;

public sealed class ReleaseScreen_specs
{
    [Test]
    public void a_good_release_from_a_curated_indexer_is_accepted_and_scored()
    {
        var screening = ReleaseScreen.Screen([Release()], Rules, Now);

        var ranked = screening.Accepted.Should().ContainSingle().Subject;
        ranked.Score.Should().Be(15 + 20, because: "curated +15, 64 seeders = 5 × log2(64) = 30, capped at 20");
        ranked.Badge.Should().Be(Badge.Orange);
    }

    [Test]
    public void a_private_tracker_scores_forty()
    {
        var ranked = Ranked(Release(indexer: Private));

        ranked.Lines.Should().Contain(l => l.Points == 40);
        ranked.Badge.Should().Be(Badge.Green);
    }

    [TestCase(Open)]
    [TestCase(Blocked)]
    [TestCase(99)]
    public void an_open_blocked_or_unrated_indexer_is_never_a_source_for_software(int indexer)
    {
        var screening = ReleaseScreen.Screen([Release(indexer: indexer)], Rules, Now);

        screening.Accepted.Should().BeEmpty();
        screening.Rejected.Single().Reasons.Should().ContainSingle(r => r.Contains("niet vertrouwd", StringComparison.Ordinal));
    }

    [Test]
    public void fewer_than_five_seeders_is_rejected()
    {
        ReleaseScreen.Screen([Release(seeders: 4)], Rules, Now).Accepted.Should().BeEmpty();
        ReleaseScreen.Screen([Release(seeders: 5)], Rules, Now).Accepted.Should().ContainSingle();
    }

    [Test]
    public void a_forty_gigabyte_game_that_downloads_two_megabytes_is_a_scam()
    {
        var screening = ReleaseScreen.Screen([Release("Big Game (40 GB) Repack", size: 2L << 20)], Rules, Now);

        screening.Rejected.Single().Reasons.Should().ContainSingle(r => r.Contains("belooft", StringComparison.Ordinal));
    }

    [Test]
    public void a_title_size_close_to_the_listing_is_fine()
    {
        ReleaseScreen.Screen([Release("Big Game (40 GB) Repack", size: 38L << 30)], Rules, Now).Accepted.Should().ContainSingle();
    }

    [TestCase("Office 2024 password inside")]
    [TestCase("Tool v2 + unlock key")]
    [TestCase("Free Download Tool")]
    [TestCase("Complete the SURVEY to get Tool")]
    [TestCase("Tool.lnk")]
    public void a_suspicious_word_in_the_title_is_rejected(string title)
    {
        ReleaseScreen.Screen([Release(title)], Rules, Now).Rejected.Should().ContainSingle();
    }

    [Test]
    public void a_blocklisted_group_is_rejected_and_an_allowlisted_one_earns_points()
    {
        ReleaseScreen.Screen([Release("Tool.v2.1-BADGROUP")], Rules, Now).Rejected.Should().ContainSingle();
        Ranked(Release("Tool.v2.1-GOODGROUP")).Lines.Should().Contain(l => l.Points == 15 && l.Reason.Contains("goede", StringComparison.Ordinal));
    }

    [Test]
    public void the_same_torrent_on_two_indexers_is_one_result_with_a_bonus()
    {
        var hash = "0123456789abcdef0123456789abcdef01234567";
        var screening = ReleaseScreen.Screen([Release(hash: hash), Release(indexer: Private, hash: hash.ToUpperInvariant())], Rules, Now);

        var ranked = screening.Accepted.Should().ContainSingle().Subject;
        ranked.Release.Indexer.Should().Be("PrivateHD", because: "the best source is shown");
        ranked.AlsoOn.Should().Equal("LinuxTracker");
        ranked.Lines.Should().Contain(l => l.Points == 15 && l.Reason.Contains("2 indexers", StringComparison.Ordinal));
    }

    [Test]
    public void a_brand_new_release_with_a_huge_swarm_loses_thirty_points()
    {
        var fake = Release(seeders: 5000) with { PublishedOn = Now.AddHours(-2) };

        Ranked(fake).Lines.Should().Contain(l => l.Points == -30);
        Ranked(Release(seeders: 5000)).Lines.Should().NotContain(l => l.Points < 0, because: "a week old is no fake swarm");
    }

    [Test]
    public void a_trusted_uploader_flag_earns_ten()
    {
        Ranked(Release() with { Trusted = true }).Lines.Should().Contain(l => l.Points == 10);
    }

    [Test]
    public void results_are_sorted_best_first_with_their_badges()
    {
        var screening = ReleaseScreen.Screen([Release("A", seeders: 5), Release("B", indexer: Private, seeders: 300)], Rules, Now);

        screening.Accepted.Select(r => (r.Release.Title, r.Score, r.Badge)).Should().Equal(("B", 60, Badge.Green), ("A", 27, Badge.Orange));
    }

    [Test]
    public void a_score_below_the_orange_threshold_is_hidden()
    {
        var fake = Release(seeders: 5000) with { PublishedOn = Now.AddHours(-2) };

        Ranked(fake).Should().BeEquivalentTo(new { Score = 15 + 20 - 30, Badge = Badge.Hidden });
    }

    [TestCase(5, 12)]
    [TestCase(16, 20)]
    [TestCase(1000, 20)]
    public void seeders_earn_five_times_their_log2_up_to_twenty(int seeders, int points)
    {
        ReleaseScreen.SeederPoints(seeders).Should().Be(points);
    }

    [TestCase("Tool.v2.1-FOO", "FOO")]
    [TestCase("[Bar] Tool v2", "Bar")]
    [TestCase("Tool v2", "")]
    public void the_group_is_read_from_the_title(string title, string group)
    {
        ReleaseScreen.Group(title).Should().Be(group);
    }
}
