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
        => new AanmeldenHandler(gebruikers, NullLogger<AanmeldenHandler>.Instance).HandleAsync(opdracht);
}
