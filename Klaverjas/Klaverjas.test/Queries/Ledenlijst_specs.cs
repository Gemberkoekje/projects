using Klaverjas.application.Commands;
using Klaverjas.application.Queries;
using static Klaverjas.test.TestHelpers.Fixtures;

namespace Klaverjas.test.Queries;

/// <summary>The member list the members can see, with Dad's switch for all of it (D22). Every name and number is invented.</summary>
public sealed class Ledenlijst_specs
{
    private static readonly Instellingen Aan = Standaard with { LedenlijstAan = true, LedenlijstTekst = "Afzeggen bij Annie" };

    private readonly Speler annie = Lid("Annie de Graaf") with { Mobiel = "06-12345678", Telefoon = "0123-456700", Email = "annie@voorbeeld.nl", Adres = "Dorpsstraat 1, 1234 AB Voorbeeld", Verjaardag = "12 maart", Functie = "Secretaris" };
    private readonly Speler kees = Lid("Kees Bakker") with { Telefoon = "0123-456701" };
    private readonly Speler bert = Invaller("Bert van Loon") with { Telefoon = "0123-456702" };
    private readonly Speler gerrit = Lid("Gerrit Kok") with { DoetMee = false, Telefoon = "0123-456703" };

    private Task<Result<Ledenlijst>> Ophalen(Instellingen instellingen, bool voorBeheer = false)
        => new LedenlijstOphalenHandler(new InMemorySpelerStore(annie, kees, bert, gerrit), new InMemoryInstellingenStore(instellingen))
            .HandleAsync(new LedenlijstOphalen { VoorBeheer = voorBeheer });

    [Test]
    public async Task the_list_is_off_until_dad_turns_it_on()
    {
        var lijst = (await Ophalen(Standaard)).Value;

        lijst.Aan.Should().BeFalse();
        lijst.Leden.Should().BeEmpty();
    }

    [Test]
    public async Task while_it_is_off_the_players_get_nothing_of_it_at_all()
    {
        var lijst = (await Ophalen(Aan with { LedenlijstAan = false })).Value;

        lijst.Should().BeEquivalentTo(new Ledenlijst { Club = Standaard.Club });
    }

    [Test]
    public async Task dad_sees_every_detail_while_it_is_off()
    {
        var lijst = (await Ophalen(Standaard, voorBeheer: true)).Value;

        lijst.Aan.Should().BeFalse();
        lijst.Leden.Select(l => (l.Naam, l.Mobiel, l.Telefoon)).Should().Equal(("Kees Bakker", string.Empty, "0123-456701"), ("Annie de Graaf", "06-12345678", "0123-456700"));
    }

    [Test]
    public async Task the_members_see_each_other_by_surname_without_substitutes_and_stopped_members()
    {
        var lijst = (await Ophalen(Aan)).Value;

        lijst.Leden.Select(l => l.Naam).Should().Equal("Kees Bakker", "Annie de Graaf");
        lijst.Leden[1].Should().Be(new LedenlijstRegel
        {
            Naam = "Annie de Graaf",
            Functie = "Secretaris",
            Mobiel = "06-12345678",
            Telefoon = "0123-456700",
            Email = "annie@voorbeeld.nl",
            Adres = "Dorpsstraat 1, 1234 AB Voorbeeld",
            Verjaardag = "12 maart",
        });
        lijst.Tekst.Should().Be("Afzeggen bij Annie");
    }

    [Test]
    public async Task dad_hears_whose_details_are_missing()
    {
        var onvolledig = (await Ophalen(Aan, voorBeheer: true)).Value.Onvolledig();

        onvolledig.Should().ContainSingle().Which.Naam.Should().Be("Kees Bakker");
        onvolledig[0].Ontbreekt().Should().Equal("e-mail", "adres", "verjaardag");
    }

    [Test]
    public async Task switching_it_on_and_off_leaves_every_other_setting_and_every_detail_alone()
    {
        var instellingen = new InMemoryInstellingenStore(Aan with { LedenlijstAan = false, Spelerswachtwoord = "klaverjas" });
        var begin = instellingen.Huidig;
        var zetten = new LedenlijstZettenHandler(instellingen, NullLogger<LedenlijstZettenHandler>.Instance);

        await zetten.HandleAsync(new LedenlijstZetten { Aan = true });
        instellingen.Huidig.Should().Be(begin with { LedenlijstAan = true });

        await zetten.HandleAsync(new LedenlijstZetten { Aan = false });
        instellingen.Huidig.Should().Be(begin);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task saving_the_settings_does_not_touch_the_switch_or_the_rules(bool aan)
    {
        var store = new InMemoryInstellingenStore(Standaard with { LedenlijstAan = aan, Spelregels = "1. Nieuw", VorigeSpelregels = "1. Oud" });

        var result = await new InstellingenOpslaanHandler(store, NullLogger<InstellingenOpslaanHandler>.Instance).HandleAsync(new InstellingenOpslaan
        {
            Club = Standaard.Club,
            PuntenAfwezig = Standaard.PuntenAfwezig,
            Speeldag = Standaard.Speeldag,
            EersteAvond = Standaard.EersteAvond,
            Kleuren = Standaard.Kleuren,
            AfzenderNaam = Standaard.AfzenderNaam,
            Antwoordadres = Standaard.Antwoordadres,
            Onderwerp = Standaard.Onderwerp,
            LedenlijstTekst = "  Afzeggen bij Annie:\r\n06-12345678 \r\n",
        });

        result.IsValid.Should().BeTrue();
        store.Huidig.Should().Match<Instellingen>(i => i.LedenlijstAan == aan && i.Spelregels == "1. Nieuw" && i.VorigeSpelregels == "1. Oud");
        store.Huidig.LedenlijstTekst.Should().Be("Afzeggen bij Annie:\n06-12345678");
    }
}
