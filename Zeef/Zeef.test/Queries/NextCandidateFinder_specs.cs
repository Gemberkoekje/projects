using NSubstitute;
using Zeef.application.Queries;
using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Queries;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class NextCandidateFinder_specs
{
    private static readonly RankedRelease Best = Ranked(Release("Krita 5.3.1 x64", indexer: Private));
    private static readonly RankedRelease Second = Ranked(Release("Krita 5.3.1 Portable", indexer: Curated));
    private static readonly RankedRelease Weak = Ranked(Release("Krita 5.3.0", indexer: Curated)) with { Badge = Badge.Hidden, Score = 10 };

    private static readonly SoftwareSearch Search = new()
    {
        Id = Guid.NewGuid(),
        Query = "krita",
        Category = Category.Software,
        When = Now,
        Accepted = [Best, Weak, Second],
    };

    [Test]
    public void offers_the_best_result_nobody_tried_yet()
    {
        var next = NextCandidateFinder.Next(Search, [Tried(Best)]);

        next.IsValid.Should().BeTrue();
        next.Value.Release.Should().Be(Second);
        next.Value.Index.Should().Be(2, "the index is the place in the stored search, hidden results included");
        next.Value.SearchId.Should().Be(Search.Id);
    }

    [Test]
    public void never_offers_a_hidden_result()
    {
        var next = NextCandidateFinder.Next(Search, [Tried(Best), Tried(Second)]);

        next.IsValid.Should().BeFalse();
        next.Messages.Single().Message.Should().Be("Er is geen volgende kandidaat meer.");
    }

    [Test]
    public void a_download_from_another_search_does_not_count_as_tried()
    {
        var elsewhere = Tried(Best) with { Query = "gimp" };
        var asGame = Tried(Best) with { Category = Category.Games };

        NextCandidateFinder.Next(Search, [elsewhere, asGame]).Value.Release.Should().Be(Best);
    }

    [Test]
    public async Task without_a_kept_search_there_is_no_next_one()
    {
        var searches = Substitute.For<ISearchStore>();
        searches.LatestAsync("krita", Category.Software, Arg.Any<CancellationToken>())
            .Returns(Result.WithMessages<SoftwareSearch>(ValidationMessage.Error("Die zoekopdracht is verlopen.")));

        var next = await new NextCandidateFinder(searches).FindAsync(Tried(Best), [Tried(Best)]);

        next.IsValid.Should().BeFalse();
    }

    private static DownloadOverview Tried(RankedRelease ranked) => new()
    {
        Id = Guid.NewGuid(),
        Title = ranked.Release.Title,
        IndexerId = ranked.Release.IndexerId,
        Query = "krita",
        Category = Category.Software,
        State = DownloadState.Rejected,
    };
}
