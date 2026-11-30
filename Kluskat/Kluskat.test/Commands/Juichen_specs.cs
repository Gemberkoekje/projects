using Kluskat.application.Commands;
using Kluskat.application.Queries;
using Kluskat.WebApp;
using Microsoft.Extensions.Logging.Abstractions;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Commands;

/// <summary>The maatje page, stickers, the dot and the cheer card, over the real handlers and in-memory stores.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Juichen_specs
{
    private readonly InMemoryGebruikerStore gebruikers = new InMemoryGebruikerStore();
    private readonly InMemoryMaatschapStore maatschappen = new InMemoryMaatschapStore();
    private readonly InMemoryAanmoedigingStore aanmoedigingen = new InMemoryAanmoedigingStore();
    private readonly InMemoryMaatjeInzage inzage = new InMemoryMaatjeInzage();
    private readonly InMemoryVoltooiingStore arieZijnLog = new InMemoryVoltooiingStore();

    private readonly Gebruiker arie = new Gebruiker { Id = Guid.NewGuid(), Naam = "Arie", IsEigenaar = true, Dier = Dier.Kat };
    private readonly Gebruiker sanne = new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne", Dier = Dier.Konijn };
    private readonly Gebruiker vreemde = new Gebruiker { Id = Guid.NewGuid(), Naam = "Vreemde", Dier = Dier.Kat };

    [SetUp]
    public async Task VullenAsync()
    {
        await gebruikers.OpslaanAsync(arie);
        await gebruikers.OpslaanAsync(sanne);
        await gebruikers.OpslaanAsync(vreemde);
        await maatschappen.OpslaanAsync(new Maatschap { Id = Guid.NewGuid(), A = arie.Id, B = sanne.Id, Sinds = Nu.AddDays(-10) });
    }

    [Test]
    public async Task a_sticker_on_a_maatjes_done_klus_is_kept()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var wc = SanneDeed("WC schoonmaken", Nu.AddHours(-2));

        var result = await JuichAsync(arie, sanne, wc, Sticker.Knap);

        result.IsValid.Should().BeTrue();
        aanmoedigingen.Alle.Should().ContainSingle().Which.Should().Match<Aanmoediging>(a =>
            a.Van == arie.Id && a.Voor == sanne.Id && a.VoltooiingId == wc.Id && a.KlusNaam == "WC schoonmaken" && a.Sticker == Sticker.Knap && a.IsNieuw);
    }

    [Test]
    public async Task a_second_tap_replaces_the_sticker()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var wc = SanneDeed("WC schoonmaken", Nu.AddHours(-2));

        await JuichAsync(arie, sanne, wc, Sticker.Knap);
        await JuichAsync(arie, sanne, wc, Sticker.Lief);

        aanmoedigingen.Alle.Should().ContainSingle().Which.Sticker.Should().Be(Sticker.Lief);
    }

    [Test]
    public async Task nobody_but_a_maatje_can_cheer()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var wc = SanneDeed("WC schoonmaken", Nu.AddHours(-2));

        var result = await JuichAsync(vreemde, sanne, wc, Sticker.Knap);

        result.IsValid.Should().BeFalse();
        aanmoedigingen.Alle.Should().BeEmpty();
    }

    [Test]
    public async Task a_klus_older_than_a_week_is_off_the_card_and_cannot_be_cheered()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var oud = SanneDeed("Oven schoonmaken", Nu.AddDays(-8));

        var result = await JuichAsync(arie, sanne, oud, Sticker.Knap);

        result.IsValid.Should().BeFalse();
        (await PaginaAsync(arie)).Maatjes.Single().Gedaan.Should().BeEmpty();
    }

    [Test]
    public async Task a_cheer_needs_a_sticker()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var wc = SanneDeed("WC schoonmaken", Nu.AddHours(-2));

        (await JuichAsync(arie, sanne, wc, Sticker.None)).IsValid.Should().BeFalse();
    }

    [Test]
    public async Task the_page_shows_the_last_week_newest_first_with_my_stickers()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var stof = SanneDeed("Stofzuigen", Nu.AddDays(-1));
        var wc = SanneDeed("WC schoonmaken", Nu.AddHours(-2));
        inzage.Draagt(sanne.GebruikerId, Accessoire.Feestmuts);
        await JuichAsync(arie, sanne, stof, Sticker.Lief);

        var kaart = (await PaginaAsync(arie)).Maatjes.Single();

        kaart.Naam.Should().Be("Sanne");
        kaart.Dier.Should().Be(Dier.Konijn);
        kaart.DezeWeek.Should().BeGreaterThan(0);
        kaart.Gedaan.Select(g => g.Naam).Should().Equal("WC schoonmaken", "Stofzuigen");
        kaart.Gedaan.Select(g => g.MijnSticker).Should().Equal(Sticker.None, Sticker.Lief);
        kaart.Gedaan.Select(g => g.VoltooiingId).Should().Equal(wc.Id, stof.Id);
    }

    [Test]
    public async Task a_taken_back_klus_leaves_the_page()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var wc = SanneDeed("WC schoonmaken", Nu.AddHours(-2));

        inzage.Terugdraaien(sanne.GebruikerId, wc.Id);

        (await PaginaAsync(arie)).Maatjes.Single().Gedaan.Should().BeEmpty();
    }

    [Test]
    public async Task the_dot_shows_until_the_page_is_opened_and_again_after_something_new()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        SanneDeed("WC schoonmaken", Nu.AddHours(-2));

        var voor = await BalkAsync(arie);
        await new MaatjesGezienHandler(Huishouden(arie), maatschappen).HandleAsync(new MaatjesGezien());
        var na = await BalkAsync(arie);
        SanneDeed("Stofzuigen", Nu.AddMinutes(-1)).Should().NotBeNull();

        voor.IetsNieuws.Should().BeTrue();
        voor.Maatjes.Should().ContainSingle().Which.Naam.Should().Be("Sanne");
        na.IetsNieuws.Should().BeFalse();
        (await BalkAsync(arie)).IetsNieuws.Should().BeFalse("the new klus is from before the page was opened");

        using var later = Clock.SetTimeForCurrentContext(() => Nu.AddHours(1));
        SanneDeed("Planten water geven", Nu.AddMinutes(30));
        (await BalkAsync(arie)).IetsNieuws.Should().BeTrue();
    }

    [Test]
    public async Task new_cheers_show_on_the_card_until_dank_je()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var wc = await ArieDeedAsync("WC schoonmaken");
        await aanmoedigingen.OpslaanAsync([new Aanmoediging { Id = Guid.NewGuid(), Van = sanne.Id, Voor = arie.Id, VoltooiingId = wc.Id, KlusNaam = "WC schoonmaken", Sticker = Sticker.Dier, Op = Nu }]);

        var kaart = await KaartAsync(arie);
        await new AanmoedigingenGezienHandler(Huishouden(arie), aanmoedigingen).HandleAsync(new AanmoedigingenGezien());

        kaart.Nieuw.Should().ContainSingle().Which.Should().Match<OntvangenAanmoediging>(a =>
            a.VanNaam == "Sanne" && a.VanDier == Dier.Konijn && a.KlusNaam == "WC schoonmaken" && a.Sticker == Sticker.Dier);
        (await KaartAsync(arie)).Nieuw.Should().BeEmpty();
    }

    [Test]
    public async Task a_cheer_on_a_taken_back_klus_does_not_show()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var wc = await ArieDeedAsync("WC schoonmaken");
        await aanmoedigingen.OpslaanAsync([new Aanmoediging { Id = Guid.NewGuid(), Van = sanne.Id, Voor = arie.Id, VoltooiingId = wc.Id, KlusNaam = "WC schoonmaken", Sticker = Sticker.Knap, Op = Nu }]);

        await arieZijnLog.LaatsteVerwijderenAsync(KlusId.Create((Uuid)wc.KlusId));

        (await KaartAsync(arie)).Nieuw.Should().BeEmpty();
    }

    [TestCase(Dier.Konijn, "Hop hop!")]
    [TestCase(Dier.Kat, "Prrr!")]
    public void the_fourth_sticker_comes_from_the_cheerers_animal(Dier dier, string woord)
    {
        Weergave.StickerNaam(Sticker.Dier, dier).Should().Be(woord);
        Weergave.StickerNaam(Sticker.Knap, dier).Should().Be("Knap!");
    }

    private Voltooiing SanneDeed(string naam, DateTime op)
    {
        var voltooiing = Voltooid(op) with { Naam = naam, Ruimte = "Toiletruimte" };
        inzage.Voltooid(sanne.GebruikerId, voltooiing);
        return voltooiing;
    }

    private async Task<Voltooiing> ArieDeedAsync(string naam)
    {
        var voltooiing = Voltooid(Nu.AddHours(-1)) with { Naam = naam };
        await arieZijnLog.ToevoegenAsync(voltooiing);
        return voltooiing;
    }

    private static HuidigHuishouden Huishouden(Gebruiker gebruiker)
    {
        var huishouden = new HuidigHuishouden();
        huishouden.Kiezen(gebruiker.GebruikerId);
        return huishouden;
    }

    private Maatjesbeelden Beelden() => new Maatjesbeelden(gebruikers, inzage);

    private Task<Result> JuichAsync(Gebruiker van, Gebruiker voor, Voltooiing voltooiing, Sticker sticker)
        => new AanmoedigenHandler(Huishouden(van), maatschappen, Beelden(), aanmoedigingen, NullLogger<AanmoedigenHandler>.Instance)
            .HandleAsync(new Aanmoedigen { Maatje = voor.Id, Voltooiing = voltooiing.Id, Sticker = sticker });

    private async Task<Maatjespagina> PaginaAsync(Gebruiker gebruiker)
        => (await new MaatjesPaginaOphalenHandler(Huishouden(gebruiker), maatschappen, Beelden(), aanmoedigingen).HandleAsync(new MaatjesPaginaOphalen())).Value;

    private async Task<Maatjesbalk> BalkAsync(Gebruiker gebruiker)
        => (await new MaatjesBalkOphalenHandler(Huishouden(gebruiker), maatschappen, gebruikers, inzage).HandleAsync(new MaatjesBalkOphalen())).Value;

    private async Task<Aanmoedigingenoverzicht> KaartAsync(Gebruiker gebruiker)
        => (await new AanmoedigingenOphalenHandler(Huishouden(gebruiker), aanmoedigingen, arieZijnLog, Beelden()).HandleAsync(new AanmoedigingenOphalen())).Value;
}
