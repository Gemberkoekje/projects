using Kluskat.application.Commands;
using Kluskat.application.Queries;
using Microsoft.Extensions.Logging.Abstractions;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Commands;

/// <summary>Invites, the welcome and the maatjes card, over the real handlers and in-memory stores.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Maatjes_specs
{
    private readonly InMemoryGebruikerStore gebruikers = new InMemoryGebruikerStore();
    private readonly InMemoryUitnodigingStore uitnodigingen = new InMemoryUitnodigingStore();
    private readonly InMemoryMaatschapStore maatschappen = new InMemoryMaatschapStore();

    private readonly Gebruiker eigenaar = new Gebruiker { Id = Guid.NewGuid(), Naam = "Arie", IsEigenaar = true, Dier = Dier.Kat };
    private readonly Gebruiker sanne = new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne", Logins = ["microsoft:7"] };

    [SetUp]
    public async Task VullenAsync()
    {
        await gebruikers.OpslaanAsync(eigenaar);
        await gebruikers.OpslaanAsync(sanne);
    }

    [Test]
    public void a_new_invite_is_open_for_a_week()
    {
        var uitnodiging = Uitnodiging.Nieuw(eigenaar.GebruikerId, Nu);

        uitnodiging.Status(Nu).Should().Be(UitnodigingStatus.Open);
        uitnodiging.Status(Nu.AddDays(7).AddSeconds(-1)).Should().Be(UitnodigingStatus.Open);
        uitnodiging.Status(Nu.AddDays(7)).Should().Be(UitnodigingStatus.Verlopen);
    }

    [Test]
    public void used_wins_over_withdrawn_and_expired()
    {
        var uitnodiging = Uitnodiging.Nieuw(eigenaar.GebruikerId, Nu) with { GebruiktDoor = sanne.Id, IngetrokkenOp = Nu };

        uitnodiging.Status(Nu.AddDays(30)).Should().Be(UitnodigingStatus.Gebruikt);
    }

    [Test]
    public void every_invite_has_its_own_unguessable_token()
    {
        var tokens = Enumerable.Range(0, 50).Select(_ => Uitnodiging.Nieuw(eigenaar.GebruikerId, Nu).Id).ToList();

        tokens.Should().OnlyHaveUniqueItems();
        tokens.Should().AllSatisfy(t => t.Should().MatchRegex("^[A-Za-z0-9_-]{22}$"));
    }

    [Test]
    public async Task the_owner_can_invite_and_gets_the_open_invite_again()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);

        var eerste = await MakenAsync(eigenaar);
        var tweede = await MakenAsync(eigenaar);

        eerste.IsValid.Should().BeTrue();
        tweede.Value.Id.Should().Be(eerste.Value.Id);
        uitnodigingen.Alle.Should().ContainSingle();
    }

    [Test]
    public async Task a_maatje_can_invite_too()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);

        var result = await MakenAsync(sanne);

        result.IsValid.Should().BeTrue();
        uitnodigingen.Alle.Should().ContainSingle().Which.Van.Should().Be(sanne.Id);
    }

    [Test]
    public async Task a_withdrawn_invite_stops_working()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var uitnodiging = (await MakenAsync(eigenaar)).Value;

        var result = await new UitnodigingIntrekkenHandler(Huishouden(eigenaar), uitnodigingen, NullLogger<UitnodigingIntrekkenHandler>.Instance)
            .HandleAsync(new UitnodigingIntrekken { Token = uitnodiging.Id });

        result.IsValid.Should().BeTrue();
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Ingetrokken);
    }

    [Test]
    public async Task only_the_inviter_can_withdraw()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var uitnodiging = (await MakenAsync(eigenaar)).Value;

        var result = await new UitnodigingIntrekkenHandler(Huishouden(sanne), uitnodigingen, NullLogger<UitnodigingIntrekkenHandler>.Instance)
            .HandleAsync(new UitnodigingIntrekken { Token = uitnodiging.Id });

        result.IsValid.Should().BeFalse();
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Open);
    }

    [Test]
    public async Task a_signed_in_account_can_take_an_invite_once()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var uitnodiging = (await MakenAsync(eigenaar)).Value;
        var aannemen = new UitnodigingAannemenHandler(
            Huishouden(sanne),
            gebruikers,
            uitnodigingen,
            Uitnodigingen(),
            new Huisgenoten(Huishouden(sanne), gebruikers, uitnodigingen, maatschappen, new InMemorySessieStore(), new InMemoryVasthoudingStore(), NullLogger<Huisgenoten>.Instance));

        var eerste = await aannemen.HandleAsync(new UitnodigingAannemen { Token = uitnodiging.Id });
        var tweede = await aannemen.HandleAsync(new UitnodigingAannemen { Token = uitnodiging.Id });

        eerste.IsValid.Should().BeTrue();
        tweede.IsValid.Should().BeFalse();
        maatschappen.Alle.Should().ContainSingle();
    }

    [Test]
    public async Task the_welcome_stores_the_animal_and_the_name()
    {
        var result = await WelkomAsync(new WelkomAfronden { Naam = "  Sanne  ", Dier = Dier.Konijn });

        result.IsValid.Should().BeTrue();
        result.Value.Dier.Should().Be(Dier.Konijn);
        result.Value.Naam.Should().Be("Sanne");
        result.Value.MoetKiezen.Should().BeFalse();
    }

    [TestCase(Dier.None, "Sanne")]
    [TestCase(Dier.Konijn, "   ")]
    public async Task the_welcome_needs_an_animal_and_a_name(Dier dier, string naam)
    {
        var result = await WelkomAsync(new WelkomAfronden { Naam = naam, Dier = dier });

        result.IsValid.Should().BeFalse();
        (await gebruikers.LadenAsync(sanne.GebruikerId)).Value.MoetKiezen.Should().BeTrue();
    }

    [Test]
    public async Task the_maatjes_card_shows_each_side_the_other_and_their_own_invite()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await gebruikers.OpslaanAsync(sanne with { Dier = Dier.Konijn });
        await maatschappen.OpslaanAsync(new Maatschap { Id = Guid.NewGuid(), A = eigenaar.Id, B = sanne.Id, Sinds = Nu });
        await MakenAsync(eigenaar);

        var voorArie = (await KaartAsync(eigenaar)).Value;
        var voorSanne = (await KaartAsync(sanne)).Value;

        voorArie.Maatjes.Should().ContainSingle().Which.Should().Match<Maatje>(m => m.Naam == "Sanne" && m.Dier == Dier.Konijn && m.Sinds == Nu);
        voorArie.KanNieuwenUitnodigen.Should().BeTrue();
        voorArie.HeeftOpenUitnodiging.Should().BeTrue();
        voorSanne.Maatjes.Should().ContainSingle().Which.Naam.Should().Be("Arie");
        voorSanne.KanNieuwenUitnodigen.Should().BeFalse();
        voorSanne.HeeftOpenUitnodiging.Should().BeFalse();

        await MakenAsync(sanne);
        (await KaartAsync(sanne)).Value.HeeftOpenUitnodiging.Should().BeTrue();
    }

    [Test]
    public async Task the_invite_page_knows_who_sent_it_and_an_unknown_token_is_not_open()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var uitnodiging = (await MakenAsync(eigenaar)).Value;
        var ophalen = new UitnodigingOphalenHandler(uitnodigingen, gebruikers);

        var open = (await ophalen.HandleAsync(new UitnodigingOphalen { Token = uitnodiging.Id })).Value;
        var onbekend = (await ophalen.HandleAsync(new UitnodigingOphalen { Token = "verzonnen" })).Value;

        open.Status.Should().Be(UitnodigingStatus.Open);
        open.VanNaam.Should().Be("Arie");
        open.VanDier.Should().Be(Dier.Kat);
        open.AlleenVoorBestaand.Should().BeFalse();
        onbekend.Status.Should().Be(UitnodigingStatus.None);
    }

    [Test]
    public async Task the_invite_page_says_a_maatjes_link_is_for_existing_accounts()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var uitnodiging = (await MakenAsync(sanne)).Value;

        var pagina = (await new UitnodigingOphalenHandler(uitnodigingen, gebruikers).HandleAsync(new UitnodigingOphalen { Token = uitnodiging.Id })).Value;

        pagina.Status.Should().Be(UitnodigingStatus.Open);
        pagina.VanNaam.Should().Be("Sanne");
        pagina.AlleenVoorBestaand.Should().BeTrue();
    }

    private static HuidigHuishouden Huishouden(Gebruiker gebruiker)
    {
        var huishouden = new HuidigHuishouden();
        huishouden.Kiezen(gebruiker.GebruikerId);
        return huishouden;
    }

    private Uitnodigingen Uitnodigingen() => new Uitnodigingen(uitnodigingen, maatschappen, NullLogger<Uitnodigingen>.Instance);

    private Task<Result<Uitnodiging>> MakenAsync(Gebruiker gebruiker)
        => new UitnodigingMakenHandler(Huishouden(gebruiker), gebruikers, uitnodigingen, NullLogger<UitnodigingMakenHandler>.Instance)
            .HandleAsync(new UitnodigingMaken());

    private Task<Result<Gebruiker>> WelkomAsync(WelkomAfronden opdracht)
        => new WelkomAfrondenHandler(Huishouden(sanne), gebruikers, NullLogger<WelkomAfrondenHandler>.Instance).HandleAsync(opdracht);

    private Task<Result<Maatjesoverzicht>> KaartAsync(Gebruiker gebruiker)
        => new MaatjesOphalenHandler(Huishouden(gebruiker), gebruikers, uitnodigingen, maatschappen).HandleAsync(new MaatjesOphalen());
}
