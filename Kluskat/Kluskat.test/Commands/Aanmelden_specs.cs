using Kluskat.application.Commands;
using Microsoft.Extensions.Logging.Abstractions;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Commands;

/// <summary>Which sign-in opens which account, and who is turned away.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Aanmelden_specs
{
    private const string Adres = "eigenaar@example.org";

    private readonly InMemoryGebruikerStore gebruikers = new InMemoryGebruikerStore();
    private readonly InMemoryUitnodigingStore uitnodigingen = new InMemoryUitnodigingStore();
    private readonly InMemoryMaatschapStore maatschappen = new InMemoryMaatschapStore();

    [Test]
    public async Task the_owners_first_google_sign_in_claims_the_owner_by_address()
    {
        var eigenaar = await EigenaarAsync();

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:1", Email = Adres, Naam = "Arie", AdresBetrouwbaar = true });

        result.IsValid.Should().BeTrue();
        result.Value.Id.Should().Be(eigenaar.Id);
        result.Value.Logins.Should().Equal("google:1");
        result.Value.Naam.Should().Be("Arie");
    }

    [Test]
    public async Task a_linked_sign_in_opens_its_account_without_the_address()
    {
        var eigenaar = await EigenaarAsync();
        await AanmeldenAsync(new Aanmelden { Login = "google:1", Email = Adres, AdresBetrouwbaar = true });

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:1", Email = "ander@example.org" });

        result.IsValid.Should().BeTrue();
        result.Value.Id.Should().Be(eigenaar.Id);
    }

    [Test]
    public async Task the_address_matches_whatever_its_case()
    {
        await EigenaarAsync();

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:1", Email = " Eigenaar@Example.ORG ", AdresBetrouwbaar = true });

        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task an_address_nobody_vouched_for_never_claims_the_owner()
    {
        await EigenaarAsync();

        var result = await AanmeldenAsync(new Aanmelden { Login = "microsoft:9", Email = Adres, AdresBetrouwbaar = false });

        result.IsValid.Should().BeFalse();
        result.Messages.Should().ContainSingle().Which.Message.Should().Be(AanmeldenHandler.NietUitgenodigd);
        gebruikers.Alle.Single().Logins.Should().BeEmpty();
    }

    [Test]
    public async Task a_stranger_is_turned_away()
    {
        await EigenaarAsync();

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:2", Email = "iemand@example.org", AdresBetrouwbaar = true });

        result.IsValid.Should().BeFalse();
        gebruikers.Alle.Should().ContainSingle();
    }

    [Test]
    public async Task a_sign_in_without_a_subject_is_refused()
    {
        await EigenaarAsync();

        var result = await AanmeldenAsync(new Aanmelden { Login = " ", Email = Adres, AdresBetrouwbaar = true });

        result.IsValid.Should().BeFalse();
        gebruikers.Alle.Single().Logins.Should().BeEmpty();
    }

    [Test]
    public async Task a_stranger_with_an_open_invite_gets_a_household_of_their_own()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var eigenaar = await EigenaarAsync();
        var uitnodiging = await UitnodigingAsync(eigenaar);

        var result = await AanmeldenAsync(new Aanmelden { Login = "microsoft:7", Email = "sanne@example.org", Naam = " Sanne ", Uitnodiging = uitnodiging.Id });

        result.IsValid.Should().BeTrue();
        result.Value.Id.Should().NotBe(eigenaar.Id);
        result.Value.IsEigenaar.Should().BeFalse();
        result.Value.MoetKiezen.Should().BeTrue();
        result.Value.Logins.Should().Equal("microsoft:7");
        result.Value.Naam.Should().Be("Sanne");
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Gebruikt);
        maatschappen.Alle.Should().ContainSingle().Which.Should().Match<Maatschap>(m => m.A == eigenaar.Id && m.B == result.Value.Id);
    }

    [Test]
    public async Task her_next_sign_in_needs_no_invite()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var uitnodiging = await UitnodigingAsync(await EigenaarAsync());
        var eerste = await AanmeldenAsync(new Aanmelden { Login = "microsoft:7", Uitnodiging = uitnodiging.Id });

        var tweede = await AanmeldenAsync(new Aanmelden { Login = "microsoft:7" });

        tweede.Value.Id.Should().Be(eerste.Value.Id);
    }

    [Test]
    public async Task a_spent_invite_lets_nobody_else_in()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var uitnodiging = await UitnodigingAsync(await EigenaarAsync());
        await AanmeldenAsync(new Aanmelden { Login = "microsoft:7", Uitnodiging = uitnodiging.Id });

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:8", Uitnodiging = uitnodiging.Id });

        result.IsValid.Should().BeFalse();
        result.Messages.Should().ContainSingle().Which.Message.Should().Be(Uitnodigingen.WerktNietMeer);
        gebruikers.Alle.Should().HaveCount(2);
    }

    [Test]
    public async Task an_expired_invite_lets_nobody_in()
    {
        var uitnodiging = await UitnodigingAsync(await EigenaarAsync());

        using var klok = Clock.SetTimeForCurrentContext(() => Nu + Uitnodiging.Geldigheid);
        var result = await AanmeldenAsync(new Aanmelden { Login = "microsoft:7", Uitnodiging = uitnodiging.Id });

        result.IsValid.Should().BeFalse();
        gebruikers.Alle.Should().ContainSingle();
    }

    [Test]
    public async Task an_unknown_token_is_no_invite()
    {
        await EigenaarAsync();

        var result = await AanmeldenAsync(new Aanmelden { Login = "microsoft:7", Uitnodiging = "verzonnen" });

        result.Messages.Should().ContainSingle().Which.Message.Should().Be(AanmeldenHandler.NietUitgenodigd);
    }

    [Test]
    public async Task a_maatjes_invite_lets_no_new_account_in()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await EigenaarAsync();
        var sanne = new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne", Logins = ["microsoft:7"], Dier = Dier.Konijn };
        await gebruikers.OpslaanAsync(sanne);
        var uitnodiging = await UitnodigingAsync(sanne);

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:9", Email = "vreemde@example.org", Uitnodiging = uitnodiging.Id });

        result.IsValid.Should().BeFalse();
        result.Messages.Should().ContainSingle().Which.Message.Should().Be(AanmeldenHandler.AlleenVoorMaatjes);
        gebruikers.Alle.Should().HaveCount(2);
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Open);
        maatschappen.Alle.Should().BeEmpty();
    }

    [Test]
    public async Task a_maatjes_invite_makes_maatjes_of_a_known_account()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await EigenaarAsync();
        var sanne = new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne", Logins = ["microsoft:7"], Dier = Dier.Konijn };
        var ceri = new Gebruiker { Id = Guid.NewGuid(), Naam = "Ceri", Logins = ["google:9"], Dier = Dier.Kat };
        await gebruikers.OpslaanAsync(sanne);
        await gebruikers.OpslaanAsync(ceri);
        var uitnodiging = await UitnodigingAsync(sanne);

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:9", Uitnodiging = uitnodiging.Id });

        result.Value.Id.Should().Be(ceri.Id);
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Gebruikt);
        maatschappen.Alle.Should().ContainSingle().Which.Should().Match<Maatschap>(m => m.A == sanne.Id && m.B == ceri.Id);
    }

    [Test]
    public async Task the_owner_signing_in_through_their_own_link_changes_nothing()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var eigenaar = await EigenaarAsync();
        await AanmeldenAsync(new Aanmelden { Login = "google:1", Email = Adres, AdresBetrouwbaar = true });
        var uitnodiging = await UitnodigingAsync(eigenaar);

        var result = await AanmeldenAsync(new Aanmelden { Login = "google:1", Uitnodiging = uitnodiging.Id });

        result.Value.Id.Should().Be(eigenaar.Id);
        uitnodigingen.Alle.Single().Status(Nu).Should().Be(UitnodigingStatus.Open);
        maatschappen.Alle.Should().BeEmpty();
    }

    [Test]
    public async Task the_owner_gets_the_cat()
    {
        var eigenaar = await EigenaarAsync();

        eigenaar.Dier.Should().Be(Dier.Kat);
        eigenaar.MoetKiezen.Should().BeFalse();
    }

    [Test]
    public async Task an_owner_from_before_the_choice_gets_the_cat_at_the_next_start()
    {
        var oud = new Gebruiker { Id = Guid.NewGuid(), Email = Adres, IsEigenaar = true };
        await gebruikers.OpslaanAsync(oud);

        var result = await EigenaarAsync();

        result.Id.Should().Be(oud.Id);
        result.Dier.Should().Be(Dier.Kat);
    }

    [Test]
    public async Task the_owner_is_created_once_and_follows_the_configured_address()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var eerste = await EigenaarAsync();

        var tweede = await new EigenaarVastleggenHandler(gebruikers, NullLogger<EigenaarVastleggenHandler>.Instance)
            .HandleAsync(new EigenaarVastleggen { Email = "nieuw@example.org" });

        tweede.IsValid.Should().BeTrue();
        tweede.Value.Id.Should().Be(eerste.Id);
        tweede.Value.Email.Should().Be("nieuw@example.org");
        tweede.Value.AangemaaktOp.Should().Be(Nu);
        gebruikers.Alle.Should().ContainSingle().Which.IsEigenaar.Should().BeTrue();
    }

    [Test]
    public async Task the_owner_needs_an_address()
    {
        var result = await new EigenaarVastleggenHandler(gebruikers, NullLogger<EigenaarVastleggenHandler>.Instance)
            .HandleAsync(new EigenaarVastleggen { Email = " " });

        result.IsValid.Should().BeFalse();
        gebruikers.Alle.Should().BeEmpty();
    }

    private async Task<Gebruiker> EigenaarAsync()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var result = await new EigenaarVastleggenHandler(gebruikers, NullLogger<EigenaarVastleggenHandler>.Instance)
            .HandleAsync(new EigenaarVastleggen { Email = Adres });

        result.IsValid.Should().BeTrue();
        return result.Value;
    }

    private Task<Result<Gebruiker>> AanmeldenAsync(Aanmelden opdracht)
        => new AanmeldenHandler(
            gebruikers,
            uitnodigingen,
            new Uitnodigingen(uitnodigingen, maatschappen, NullLogger<Uitnodigingen>.Instance),
            NullLogger<AanmeldenHandler>.Instance).HandleAsync(opdracht);

    private async Task<Uitnodiging> UitnodigingAsync(Gebruiker van)
    {
        var uitnodiging = Uitnodiging.Nieuw(van.GebruikerId, Nu);
        await uitnodigingen.OpslaanAsync(uitnodiging);
        return uitnodiging;
    }
}
