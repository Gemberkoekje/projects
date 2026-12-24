using Klaverjas.application.Commands;
using Klaverjas.application.Queries;
using static Klaverjas.test.TestHelpers.Fixtures;

namespace Klaverjas.test.Commands;

/// <summary>
/// Dad takes out an evening entered by mistake, and can put it back (D21). The case behind it: on
/// 22 December 2026 he saved the first evening of 2027 with zeros, and the program moved on to week 3.
/// </summary>
public sealed class AvondWeghalen_specs
{
    private static readonly DateOnly December14 = new DateOnly(2026, 12, 14);
    private static readonly DateOnly Januari11 = new DateOnly(2027, 01, 11);
    private static readonly DateOnly Januari18 = new DateOnly(2027, 01, 18);
    private static readonly DateTime Kerstavond = new DateTime(2026, 12, 24, 19, 00, 00, DateTimeKind.Utc);

    private readonly Speler annie = Lid("Annie de Graaf");
    private readonly Speler kees = Lid("Kees Bakker");
    private readonly Speler bert = Invaller("Bert van Loon");
    private InMemoryAvondStore avonden = new InMemoryAvondStore();
    private InMemoryInstellingenStore instellingen = new InMemoryInstellingenStore();
    private InMemoryOnlineStandStore online = new InMemoryOnlineStandStore();
    private InMemorySpelerStore spelers = new InMemorySpelerStore();

    // NUnit shares one instance across the tests: every test starts from Dad's December.
    [SetUp]
    public void DecemberVanPapa()
    {
        avonden = new InMemoryAvondStore(
            Avond(December14, Speelt(annie, 4800), Speelt(kees, 4500), Speelt(bert, 5000)),
            Avond(Januari11, Speelt(annie, 0), Speelt(kees, 0)));
        instellingen = new InMemoryInstellingenStore(Standaard with { EersteAvond = Januari11 });
        online = new InMemoryOnlineStandStore();
        spelers = new InMemorySpelerStore(annie, kees, bert);
    }

    private async Task<Result> WeghalenAsync(DateOnly datum)
        => await new AvondWeghalenHandler(avonden, NullLogger<AvondWeghalenHandler>.Instance).HandleAsync(new AvondWeghalen { Datum = datum });

    private async Task<Result> TerugzettenAsync(DateOnly datum)
        => await new AvondTerugzettenHandler(avonden, spelers, instellingen, NullLogger<AvondTerugzettenHandler>.Instance).HandleAsync(new AvondTerugzetten { Datum = datum });

    private async Task<AvondWeghalenVraag> VraagAsync(DateOnly datum)
        => (await new AvondWeghalenOphalenHandler(avonden, instellingen).HandleAsync(new AvondWeghalenOphalen { Datum = datum })).Value;

    private async Task<AvondenOverzicht> OverzichtAsync(DateTime nu)
    {
        using (Clock.SetTimeForCurrentContext(() => nu))
        {
            var handler = new AvondenOphalenHandler(avonden, instellingen, new InMemoryVoorbereidingStore(), spelers, online, new InMemoryVerzendingStore());
            return (await handler.HandleAsync(new AvondenOphalen())).Value;
        }
    }

    private async Task OnlineZettenAsync()
        => (await new StandOnlineZettenHandler(avonden, spelers, instellingen, online, NullLogger<StandOnlineZettenHandler>.Instance).HandleAsync(new StandOnlineZetten())).IsValid.Should().BeTrue();

    [Test]
    public async Task without_the_evening_the_next_one_and_the_season_are_as_before()
    {
        (await OverzichtAsync(Kerstavond)).VolgendeAvond.Should().Be(Januari18, because: "this is what Dad was stuck on");

        (await WeghalenAsync(Januari11)).IsValid.Should().BeTrue();

        var overzicht = await OverzichtAsync(Kerstavond);
        overzicht.VolgendeAvond.Should().Be(Januari11);
        overzicht.VolgendeBegintSeizoen.Should().BeTrue();
        overzicht.Regels.Select(r => r.Datum).Should().Equal(December14);
        overzicht.Weggehaald.Should().ContainSingle().Which.Should().Match<WeggehaaldeRegel>(w => w.Datum == Januari11 && w.Gespeeld == 2);
    }

    [Test]
    public async Task the_question_says_what_changes()
    {
        (await VraagAsync(Januari11)).Should().Match<AvondWeghalenVraag>(v =>
            v.Gespeeld == 2 && v.ZonderPunten
            && v.VolgendeVerandert && v.VolgendeAvond == Januari11
            && v.LaatsteVerandert && v.LaatsteAvond == December14);
    }

    [Test]
    public async Task the_question_about_an_earlier_evening_leaves_the_rest_alone()
    {
        (await VraagAsync(December14)).Should().Match<AvondWeghalenVraag>(v =>
            v.Gespeeld == 3 && !v.ZonderPunten && !v.VolgendeVerandert && !v.LaatsteVerandert);
    }

    [Test]
    public async Task asking_changes_nothing()
    {
        await VraagAsync(Januari11);

        avonden.Alle.Should().HaveCount(2);
        (await avonden.WeggehaaldAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task the_only_evening_leaves_no_standings()
    {
        avonden = new InMemoryAvondStore(Avond(December14, Speelt(annie, 4800)));

        (await VraagAsync(December14)).LaatsteAvond.Should().Be(DateOnly.MinValue);
    }

    [Test]
    public async Task an_evening_that_is_not_entered_cannot_be_removed()
    {
        (await WeghalenAsync(Januari18)).IsValid.Should().BeFalse();
        avonden.Alle.Should().HaveCount(2);
    }

    [Test]
    public async Task put_back_the_evening_is_as_it_was()
    {
        var voor = avonden.Alle.Single(a => a.Datum == December14);
        await WeghalenAsync(December14);
        avonden.Alle.Should().ContainSingle();

        (await TerugzettenAsync(December14)).IsValid.Should().BeTrue();

        avonden.Alle.Single(a => a.Datum == December14).Should().BeEquivalentTo(voor);
        (await avonden.WeggehaaldAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task an_evening_entered_again_is_never_overwritten()
    {
        await WeghalenAsync(Januari11);
        await avonden.OpslaanAsync(Avond(Januari11, Speelt(annie, 4700), Speelt(kees, 4600)));

        (await TerugzettenAsync(Januari11)).IsValid.Should().BeFalse();

        avonden.Alle.Single(a => a.Datum == Januari11).Uitslagen.Select(u => u.Punten).Should().Equal(4700, 4600);
        (await OverzichtAsync(Kerstavond)).Weggehaald.Should().BeEmpty();
    }

    [Test]
    public async Task an_evening_that_was_not_removed_cannot_be_put_back()
    {
        (await TerugzettenAsync(December14)).IsValid.Should().BeFalse();
    }

    [Test]
    public async Task an_evening_marked_free_since_stays_removed()
    {
        await WeghalenAsync(Januari11);
        instellingen = new InMemoryInstellingenStore(Standaard with { GeenSpeelavonden = [new GeenSpeelavond { Datum = Januari11, Reden = "Zaal dicht" }] });

        (await TerugzettenAsync(Januari11)).IsValid.Should().BeFalse();
        (await avonden.WeggehaaldAsync()).Should().ContainSingle();
    }

    [Test]
    public async Task a_substitute_removed_since_does_not_come_back_with_the_evening()
    {
        await WeghalenAsync(December14);
        await spelers.WeghalenAsync(bert.Id);

        await TerugzettenAsync(December14);

        avonden.Alle.Single(a => a.Datum == December14).Uitslagen.Select(u => u.SpelerId).Should().Equal(annie.Id, kees.Id);
    }

    [Test]
    public async Task last_seasons_removed_evening_can_still_be_put_back()
    {
        await WeghalenAsync(December14);

        var overzicht = await OverzichtAsync(Kerstavond);
        overzicht.Regels.Select(r => r.Datum).Should().Equal([Januari11], because: "the season on the screen is 2027");
        overzicht.Weggehaald.Should().ContainSingle().Which.Datum.Should().Be(December14);
    }

    [Test]
    public async Task the_players_see_the_removed_evening_until_the_standings_go_online_again()
    {
        await OnlineZettenAsync();
        (await OverzichtAsync(Kerstavond)).NogOnline.Should().Be(DateOnly.MinValue);

        await WeghalenAsync(Januari11);
        var overzicht = await OverzichtAsync(Kerstavond);
        overzicht.NogOnline.Should().Be(Januari11);
        overzicht.IsOnline(December14).Should().BeFalse(because: "the standings online are those of 2027");

        await OnlineZettenAsync();
        overzicht = await OverzichtAsync(Kerstavond);
        overzicht.NogOnline.Should().Be(DateOnly.MinValue);
        overzicht.IsOnline(December14).Should().BeTrue();
    }

    [Test]
    public async Task a_removed_evening_in_the_middle_of_the_season_is_still_online_too()
    {
        var december7 = December14.AddDays(-7);
        avonden = new InMemoryAvondStore(Avond(december7, Speelt(annie, 4100)), Avond(December14, Speelt(annie, 4800)));
        await OnlineZettenAsync();

        await WeghalenAsync(december7);

        (await OverzichtAsync(Kerstavond)).NogOnline.Should().Be(december7);
    }
}
