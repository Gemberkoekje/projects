using Kluskat.application.Commands;
using Kluskat.application.Queries;
using Kluskat.WebApp;
using Kluskat.WebApp.Kat;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Claims;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Commands;

/// <summary>Coats: which animal has which, switching animal, the sprite, the cookie and what a maatje sees.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Vacht_specs
{
    private readonly InMemoryGebruikerStore gebruikers = new InMemoryGebruikerStore();
    private readonly Gebruiker arie = new Gebruiker { Id = Guid.NewGuid(), Naam = "Arie", IsEigenaar = true, Dier = Dier.Kat };

    [SetUp]
    public Task VullenAsync() => gebruikers.OpslaanAsync(arie);

    [Test]
    public void each_animal_has_five_coats_with_its_old_look_first()
    {
        Vachten.VoorDier(Dier.Kat).Should().Equal(Vacht.Rood, Vacht.Grijs, Vacht.Zwart, Vacht.Wit, Vacht.Lapjes);
        Vachten.VoorDier(Dier.Konijn).Should().Equal(Vacht.Grijs, Vacht.Bruin, Vacht.Zwart, Vacht.Wit, Vacht.Wildkleur);
        Vachten.Standaard(Dier.None).Should().Be(Vacht.Rood);
    }

    [TestCase(Dier.Kat, Vacht.None, Vacht.Rood)]
    [TestCase(Dier.Konijn, Vacht.None, Vacht.Grijs)]
    [TestCase(Dier.Konijn, Vacht.Lapjes, Vacht.Grijs)]
    [TestCase(Dier.Kat, Vacht.Bruin, Vacht.Rood)]
    [TestCase(Dier.Konijn, Vacht.Zwart, Vacht.Zwart)]
    public void a_coat_the_animal_cannot_have_draws_its_default(Dier dier, Vacht vacht, Vacht getekend)
    {
        Vachten.Van(dier, vacht).Should().Be(getekend);
    }

    [Test]
    public async Task picking_a_coat_keeps_the_animal()
    {
        var result = await KiesAsync(new UiterlijkKiezen { Vacht = Vacht.Lapjes });

        result.Value.Dier.Should().Be(Dier.Kat);
        result.Value.Vacht.Should().Be(Vacht.Lapjes);
    }

    [Test]
    public async Task switching_animal_keeps_a_coat_both_have()
    {
        await KiesAsync(new UiterlijkKiezen { Vacht = Vacht.Zwart });

        var result = await KiesAsync(new UiterlijkKiezen { Dier = Dier.Konijn });

        result.Value.Dier.Should().Be(Dier.Konijn);
        result.Value.Vacht.Should().Be(Vacht.Zwart);
    }

    [Test]
    public async Task switching_animal_drops_a_coat_the_other_has_not()
    {
        await KiesAsync(new UiterlijkKiezen { Vacht = Vacht.Lapjes });

        var result = await KiesAsync(new UiterlijkKiezen { Dier = Dier.Konijn });

        result.Value.Vacht.Should().Be(Vacht.Grijs);
    }

    [Test]
    public async Task a_coat_of_the_other_animal_is_refused()
    {
        var result = await KiesAsync(new UiterlijkKiezen { Vacht = Vacht.Bruin });

        result.IsValid.Should().BeFalse();
        (await gebruikers.LadenAsync(arie.GebruikerId)).Value.Vacht.Should().Be(Vacht.None);
    }

    [Test]
    public async Task a_maatje_sees_the_coat()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var sanne = new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne", Dier = Dier.Konijn, Vacht = Vacht.Bruin };
        await gebruikers.OpslaanAsync(sanne);
        var maatschappen = new InMemoryMaatschapStore();
        await maatschappen.OpslaanAsync(new Maatschap { Id = Guid.NewGuid(), A = arie.Id, B = sanne.Id, Sinds = Nu });
        var beelden = new Maatjesbeelden(gebruikers, new InMemoryMaatjeInzage());

        var pagina = await new MaatjesPaginaOphalenHandler(Huishouden(), maatschappen, beelden, new InMemoryAanmoedigingStore()).HandleAsync(new MaatjesPaginaOphalen());

        pagina.Value.Maatjes.Single().Vacht.Should().Be(Vacht.Bruin);
    }

    [TestCase(Dier.Kat)]
    [TestCase(Dier.Konijn)]
    public void every_coat_but_the_default_changes_the_drawing(Dier dier)
    {
        var standaard = DierSprite.Svg(dier, KatHouding.Zit);

        Vachten.VoorDier(dier).Skip(1).Should().AllSatisfy(v => DierSprite.Svg(dier, KatHouding.Zit, vacht: v).Should().NotBe(standaard));
        DierSprite.Svg(dier, KatHouding.Zit, vacht: Vachten.Standaard(dier)).Should().Be(standaard);
        Vachten.VoorDier(dier).Select(v => DierSprite.Svg(dier, KatHouding.Blij, vacht: v)).Should().OnlyHaveUniqueItems();
    }

    [Test]
    public void another_animals_coat_draws_the_default()
    {
        DierSprite.Svg(Dier.Konijn, KatHouding.Zit, vacht: Vacht.Lapjes).Should().Be(DierSprite.Svg(Dier.Konijn, KatHouding.Zit));
    }

    [Test]
    public void the_cookie_carries_the_coat_and_an_old_cookie_reads_as_the_default()
    {
        var principal = Aanmelding.Principal(arie with { Vacht = Vacht.Zwart });
        var oud = new ClaimsPrincipal(new ClaimsIdentity([new Claim(Aanmelding.GebruikerClaim, arie.Id.ToString())], "Cookies"));

        Aanmelding.Vacht(principal).Should().Be(Vacht.Zwart);
        Aanmelding.Vacht(oud).Should().Be(Vacht.None);
    }

    private HuidigHuishouden Huishouden()
    {
        var huishouden = new HuidigHuishouden();
        huishouden.Kiezen(arie.GebruikerId);
        return huishouden;
    }

    private Task<Result<Gebruiker>> KiesAsync(UiterlijkKiezen opdracht)
        => new UiterlijkKiezenHandler(Huishouden(), gebruikers, NullLogger<UiterlijkKiezenHandler>.Instance).HandleAsync(opdracht);
}
