using Kluskat.application.Commands;
using Kluskat.application.Queries;
using Microsoft.Extensions.Logging.Abstractions;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Commands;

/// <summary>Sharing a list (DESIGN.md §10): housemate links, joining, stopping, the card.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Huisgenoten_specs
{
    private readonly InMemoryGebruikerStore gebruikers = new InMemoryGebruikerStore();
    private readonly InMemoryUitnodigingStore uitnodigingen = new InMemoryUitnodigingStore();
    private readonly InMemoryMaatschapStore maatschappen = new InMemoryMaatschapStore();
    private readonly InMemorySessieStore sessies = new InMemorySessieStore();
    private readonly InMemoryVasthoudingStore vasthoudingen = new InMemoryVasthoudingStore();

    private readonly Gebruiker eigenaar = new Gebruiker { Id = Guid.NewGuid(), Naam = "Arie", IsEigenaar = true, Dier = Dier.Kat, Logins = ["google:1"] };
    private readonly Gebruiker noor = new Gebruiker { Id = Guid.NewGuid(), Naam = "Noor", Dier = Dier.Konijn, Logins = ["google:2"] };
    private readonly Gebruiker daan = new Gebruiker { Id = Guid.NewGuid(), Naam = "Daan", Dier = Dier.Kat, Logins = ["microsoft:3"] };
    private readonly Gebruiker sanne = new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne", Dier = Dier.Konijn, Logins = ["google:4"] };

    [SetUp]
    public async Task VullenAsync()
    {
        foreach (var gebruiker in new[] { eigenaar, noor, daan, sanne })
        {
            await gebruikers.OpslaanAsync(gebruiker);
        }
    }

    [Test]
    public async Task a_housemate_link_is_its_own_kind_and_handed_out_again_while_open()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);

        var maatje = await MakenAsync(noor, huisgenoot: false);
        var eerste = await MakenAsync(noor, huisgenoot: true);
        var tweede = await MakenAsync(noor, huisgenoot: true);

        eerste.Value.Huisgenoot.Should().BeTrue();
        eerste.Value.Id.Should().NotBe(maatje.Value.Id);
        tweede.Value.Id.Should().Be(eerste.Value.Id);
        uitnodigingen.Alle.Should().HaveCount(2);
    }

    [Test]
    public async Task taking_a_housemate_link_shares_the_list_and_makes_maatjes()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var link = (await MakenAsync(noor, huisgenoot: true)).Value;
        await sessies.OpslaanAsync(new Sessie { LaatsteActiviteit = Nu, Overgeslagen = [Guid.NewGuid()] });

        var result = await AannemenAsync(daan, link);

        result.IsValid.Should().BeTrue();
        var nu = (await gebruikers.LadenAsync(daan.GebruikerId)).Value;
        nu.Lijst.Should().Be(noor.GebruikerId);
        nu.HuishoudenSinds.Should().Be(Nu);
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Gebruikt);
        maatschappen.Alle.Should().ContainSingle().Which.Met(noor.Id).Should().BeTrue();
        sessies.Sessie.Overgeslagen.Should().BeEmpty("the skips were about the parked list");
    }

    [Test]
    public async Task already_maatjes_stay_one_pair()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await maatschappen.OpslaanAsync(new Maatschap { Id = Guid.NewGuid(), A = noor.Id, B = daan.Id, Sinds = Nu });
        var link = (await MakenAsync(noor, huisgenoot: true)).Value;

        await AannemenAsync(daan, link);

        maatschappen.Alle.Should().ContainSingle();
    }

    [Test]
    public async Task a_house_holds_two()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var link = (await MakenAsync(noor, huisgenoot: true)).Value;
        await AannemenAsync(daan, link);

        var nogEen = await MakenAsync(noor, huisgenoot: true);
        var vanDaan = await MakenAsync(daan, huisgenoot: true);

        nogEen.IsValid.Should().BeFalse();
        vanDaan.IsValid.Should().BeFalse();
    }

    [Test]
    public async Task an_open_link_stops_working_once_the_house_is_full()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var eerste = Uitnodiging.Nieuw(noor.GebruikerId, Nu, huisgenoot: true);
        var tweede = Uitnodiging.Nieuw(noor.GebruikerId, Nu, huisgenoot: true);
        await uitnodigingen.OpslaanAsync(eerste);
        await uitnodigingen.OpslaanAsync(tweede);
        await AannemenAsync(daan, eerste);

        var result = await AannemenAsync(sanne, tweede);

        result.IsValid.Should().BeFalse();
        (await gebruikers.LadenAsync(sanne.GebruikerId)).Value.DeeltLijstVanAnder.Should().BeFalse();
    }

    [Test]
    public async Task someone_who_shares_a_list_must_stop_before_joining_another()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await AannemenAsync(daan, (await MakenAsync(noor, huisgenoot: true)).Value);
        var vanSanne = (await MakenAsync(sanne, huisgenoot: true)).Value;

        var lid = await AannemenAsync(daan, vanSanne);
        var eigenaarVanDeLijst = await AannemenAsync(noor, vanSanne);

        lid.Messages.Should().ContainSingle().Which.Message.Should().Contain("de lijst van Noor");
        eigenaarVanDeLijst.Messages.Should().ContainSingle().Which.Message.Should().Contain("je lijst al met Daan");
        (await gebruikers.OpLijstAsync(sanne.GebruikerId)).Should().BeEmpty();
    }

    [Test]
    public async Task your_own_housemate_link_shares_nothing()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var link = (await MakenAsync(noor, huisgenoot: true)).Value;

        var result = await AannemenAsync(noor, link);

        result.IsValid.Should().BeFalse();
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Open);
    }

    [Test]
    public async Task a_housemate_link_makes_no_account_not_even_the_owners()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var link = (await MakenAsync(eigenaar, huisgenoot: true)).Value;

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:99", Email = "nieuw@example.org", Uitnodiging = link.Id });

        result.Messages.Should().ContainSingle().Which.Message.Should().Be(AanmeldenHandler.AlleenVoorHuisgenoten);
        gebruikers.Alle.Should().HaveCount(4);
    }

    [Test]
    public async Task signing_in_through_a_housemate_link_shares_nothing_before_the_choice()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var link = (await MakenAsync(noor, huisgenoot: true)).Value;

        var result = await AanmeldenAsync(new Aanmelden { Login = "microsoft:3", Uitnodiging = link.Id });

        result.Value.Id.Should().Be(daan.Id);
        result.Value.DeeltLijstVanAnder.Should().BeFalse();
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Open);
        maatschappen.Alle.Should().BeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task either_housemate_can_stop_and_the_one_who_shared_gets_their_own_list_back(bool doorDaan)
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await AannemenAsync(daan, (await MakenAsync(noor, huisgenoot: true)).Value);
        await vasthoudingen.VervangenAsync(daan.GebruikerId, [new Vasthouding { Id = Guid.NewGuid(), Door = daan.Id, Tot = Nu.AddMinutes(30) }]);

        var result = doorDaan
            ? await StoppenAsync(daan, noor)
            : await StoppenAsync(noor, daan);

        result.IsValid.Should().BeTrue();
        var nu = (await gebruikers.LadenAsync(daan.GebruikerId)).Value;
        nu.Lijst.Should().Be(daan.GebruikerId);
        nu.HuishoudenSinds.Should().Be(DateTime.MinValue);
        vasthoudingen.Alle.Should().BeEmpty("Daan's holds on the shared list go with him");
        maatschappen.Alle.Should().ContainSingle("they stay maatjes");
    }

    [Test]
    public async Task stopping_needs_a_shared_list()
    {
        var result = await StoppenAsync(noor, sanne);

        result.IsValid.Should().BeFalse();
    }

    [Test]
    public async Task the_card_shows_each_side_the_other()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        (await KaartAsync(noor)).Value.KanUitnodigen.Should().BeTrue();
        await AannemenAsync(daan, (await MakenAsync(noor, huisgenoot: true)).Value);

        var voorNoor = (await KaartAsync(noor)).Value;
        var voorDaan = (await KaartAsync(daan)).Value;

        voorNoor.Huisgenoten.Should().ContainSingle().Which.Should().Match<Huisgenootoverzicht>(h => h.Naam == "Daan" && h.Sinds == Nu);
        voorNoor.DeeltLijstVanAnder.Should().BeFalse();
        voorNoor.KanUitnodigen.Should().BeFalse();
        voorDaan.Huisgenoten.Should().ContainSingle().Which.Naam.Should().Be("Noor");
        voorDaan.DeeltLijstVanAnder.Should().BeTrue();
    }

    [Test]
    public async Task the_maatjes_card_does_not_show_a_housemate_link()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await MakenAsync(noor, huisgenoot: true);

        var kaart = await new MaatjesOphalenHandler(Huishouden(noor), gebruikers, uitnodigingen, maatschappen).HandleAsync(new MaatjesOphalen());

        kaart.Value.HeeftOpenUitnodiging.Should().BeFalse();
    }

    [Test]
    public async Task the_invite_page_knows_a_housemate_link()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var link = (await MakenAsync(eigenaar, huisgenoot: true)).Value;

        var pagina = (await new UitnodigingOphalenHandler(uitnodigingen, gebruikers).HandleAsync(new UitnodigingOphalen { Token = link.Id })).Value;

        pagina.Huisgenoot.Should().BeTrue();
        pagina.AlleenVoorBestaand.Should().BeTrue("not even the owner's housemate link makes an account");
    }

    private static HuidigHuishouden Huishouden(Gebruiker gebruiker)
    {
        var huishouden = new HuidigHuishouden();
        huishouden.Kiezen(gebruiker.GebruikerId, gebruiker.Lijst);
        return huishouden;
    }

    private async Task<HuidigHuishouden> ActueelAsync(Gebruiker gebruiker)
        => Huishouden((await gebruikers.LadenAsync(gebruiker.GebruikerId)).Value);

    private Huisgenoten Huisgenoten(HuidigHuishouden huishouden)
        => new Huisgenoten(huishouden, gebruikers, uitnodigingen, maatschappen, sessies, vasthoudingen, NullLogger<Huisgenoten>.Instance);

    private async Task<Result<Uitnodiging>> MakenAsync(Gebruiker gebruiker, bool huisgenoot)
        => await new UitnodigingMakenHandler(await ActueelAsync(gebruiker), gebruikers, uitnodigingen, NullLogger<UitnodigingMakenHandler>.Instance)
            .HandleAsync(new UitnodigingMaken { Huisgenoot = huisgenoot });

    private async Task<Result> AannemenAsync(Gebruiker gebruiker, Uitnodiging uitnodiging)
    {
        var huishouden = await ActueelAsync(gebruiker);
        return await new UitnodigingAannemenHandler(
            huishouden,
            gebruikers,
            uitnodigingen,
            new Uitnodigingen(uitnodigingen, maatschappen, NullLogger<Uitnodigingen>.Instance),
            Huisgenoten(huishouden)).HandleAsync(new UitnodigingAannemen { Token = uitnodiging.Id });
    }

    private async Task<Result> StoppenAsync(Gebruiker gebruiker, Gebruiker huisgenoot)
        => await new DelenStoppenHandler(Huisgenoten(await ActueelAsync(gebruiker))).HandleAsync(new DelenStoppen { Huisgenoot = huisgenoot.GebruikerId });

    private async Task<Result<Huisgenotenkaart>> KaartAsync(Gebruiker gebruiker)
        => await new HuisgenotenOphalenHandler(await ActueelAsync(gebruiker), gebruikers, uitnodigingen).HandleAsync(new HuisgenotenOphalen());

    private Task<Result<Gebruiker>> AanmeldenAsync(Aanmelden opdracht)
        => new AanmeldenHandler(
            gebruikers,
            uitnodigingen,
            new Uitnodigingen(uitnodigingen, maatschappen, NullLogger<Uitnodigingen>.Instance),
            NullLogger<AanmeldenHandler>.Instance).HandleAsync(opdracht);
}
