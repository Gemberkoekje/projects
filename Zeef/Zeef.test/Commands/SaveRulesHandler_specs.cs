using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zeef.application.Commands;

namespace Zeef.test.Commands;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class SaveRulesHandler_specs
{
    private static readonly SaveRules Valid = new()
    {
        Tiers = new Dictionary<int, IndexerTier> { [1] = IndexerTier.Private, [2] = IndexerTier.None },
        BlockedWords = [" password ", string.Empty, "PASSWORD", "keygen"],
        Allowlist = ["GOODGROUP"],
        Blocklist = [],
        MinimumSeeders = 5,
        GreenFrom = 50,
        OrangeFrom = 25,
    };

    [Test]
    public void cleans_the_lists_and_drops_unrated_indexers()
    {
        var rules = SaveRulesHandler.Check(Valid);

        rules.IsValid.Should().BeTrue();
        rules.Value.BlockedWords.Should().Equal("password", "keygen");
        rules.Value.Tiers.Should().ContainSingle().Which.Should().Be(new KeyValuePair<int, IndexerTier>(1, IndexerTier.Private));
    }

    [TestCase(-1, 50, 25, "Minimaal seeders moet tussen 0 en 1000 liggen.")]
    [TestCase(1001, 50, 25, "Minimaal seeders moet tussen 0 en 1000 liggen.")]
    [TestCase(5, 50, -1, "Oranje vanaf kan niet negatief zijn.")]
    [TestCase(5, 25, 25, "Groen vanaf moet hoger zijn dan oranje vanaf.")]
    public void refuses_thresholds_that_make_no_sense(int seeders, int green, int orange, string message)
    {
        var rules = SaveRulesHandler.Check(Valid with { MinimumSeeders = seeders, GreenFrom = green, OrangeFrom = orange });

        rules.IsValid.Should().BeFalse();
        rules.Messages.Select(m => m.Message).Should().Contain(message);
    }

    [Test]
    public async Task stores_only_checked_rules()
    {
        var store = Substitute.For<IRuleSetStore>();
        var handler = new SaveRulesHandler(store, NullLogger<SaveRulesHandler>.Instance);

        (await handler.HandleAsync(Valid with { GreenFrom = 0 })).IsValid.Should().BeFalse();
        await store.DidNotReceiveWithAnyArgs().SaveAsync(default!, default);

        (await handler.HandleAsync(Valid)).IsValid.Should().BeTrue();
        await store.Received(1).SaveAsync(Arg.Is<RuleSet>(r => r.MinimumSeeders == 5), Arg.Any<CancellationToken>());
    }
}
