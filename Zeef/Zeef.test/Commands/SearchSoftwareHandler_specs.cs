using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zeef.application.Commands;
using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Commands;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class SearchSoftwareHandler_specs
{
    private readonly IIndexerSearch prowlarr = Substitute.For<IIndexerSearch>();
    private readonly IRuleSetStore rules = Substitute.For<IRuleSetStore>();
    private readonly ISearchStore searches = Substitute.For<ISearchStore>();
    private readonly SearchSoftwareHandler handler;

    public SearchSoftwareHandler_specs()
    {
        rules.LoadAsync(Arg.Any<CancellationToken>()).Returns(Rules);
        prowlarr.IndexersAsync(Arg.Any<CancellationToken>()).Returns(Result.For<IReadOnlyList<Indexer>>(
        [
            new Indexer { Id = Curated, Name = "LinuxTracker", Enabled = true },
            new Indexer { Id = Private, Name = "PrivateHD", Enabled = true },
            new Indexer { Id = Blocked, Name = "Nope", Enabled = true },
        ]));
        handler = new SearchSoftwareHandler(prowlarr, rules, searches, NullLogger<SearchSoftwareHandler>.Instance);
    }

    [Test]
    public async Task asks_each_allowed_indexer_on_its_own_and_never_a_blocked_one()
    {
        Answers(Curated, [Release()]);
        Answers(Private, [Release("Debian 13.2 netinst", indexer: Private)]);

        var search = await SearchAsync();

        search.Value.Searched.Should().Be(2);
        search.Value.Accepted.Should().HaveCount(2);
        search.Value.Warnings.Should().BeEmpty();
        await prowlarr.DidNotReceive().SearchAsync(Arg.Any<string>(), Arg.Any<Category>(), Arg.Is<IReadOnlyCollection<int>>(ids => ids.Contains(Blocked)), Arg.Any<CancellationToken>());
        await searches.Received(1).SaveAsync(search.Value, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task an_indexer_that_does_not_answer_becomes_a_warning_not_a_failed_search()
    {
        Answers(Curated, [Release()]);
        Fails(Private, "Prowlarr gaf geen antwoord op tijd.");

        var search = await SearchAsync();

        search.IsValid.Should().BeTrue();
        search.Value.Accepted.Should().ContainSingle();
        search.Value.Warnings.Should().ContainSingle()
            .Which.Should().StartWith("PrivateHD antwoordde niet; de rest is wel doorzocht.")
            .And.Contain("Prowlarr gaf geen antwoord op tijd.");
    }

    [Test]
    public async Task when_no_indexer_answers_the_search_fails_with_the_reason()
    {
        Fails(Curated, "Prowlarr gaf geen antwoord op tijd.");
        Fails(Private, "Prowlarr gaf geen antwoord op tijd.");

        var search = await SearchAsync();

        search.IsValid.Should().BeFalse();
        search.Messages.Should().ContainSingle().Which.Message.Should().Be("Prowlarr gaf geen antwoord op tijd.");
        await searches.DidNotReceiveWithAnyArgs().SaveAsync(default!, default);
    }

    private async Task<Result<SoftwareSearch>> SearchAsync()
    {
        using var clock = Clock.SetTimeForCurrentContext(() => Now);
        return await handler.HandleAsync(new SearchSoftware { Query = "debian", Category = Category.Software });
    }

    private void Answers(int indexer, IReadOnlyList<Release> releases)
        => prowlarr.SearchAsync("debian", Category.Software, Arg.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { indexer })), Arg.Any<CancellationToken>())
            .Returns(Result.For(releases));

    private void Fails(int indexer, string message)
        => prowlarr.SearchAsync("debian", Category.Software, Arg.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { indexer })), Arg.Any<CancellationToken>())
            .Returns(Result.WithMessages<IReadOnlyList<Release>>(ValidationMessage.Error(message)));
}
