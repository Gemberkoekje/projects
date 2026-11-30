using Kluskat.WebApp;
using System.Security.Claims;

namespace Kluskat.test.Web;

/// <summary>From a provider's claims to the sign-in command, and from an account to the cookie and back.</summary>
public sealed class Aanmelding_specs
{
    [Test]
    public void a_google_sign_in_with_a_verified_address_is_trusted()
    {
        var opdracht = Aanmelding.Opdracht(Extern(("email_verified", "True")), Aanmelding.Google);

        opdracht.Login.Should().Be("google:108");
        opdracht.Email.Should().Be("iemand@example.org");
        opdracht.Naam.Should().Be("Sanne");
        opdracht.AdresBetrouwbaar.Should().BeTrue();
    }

    [Test]
    public void a_google_sign_in_without_a_verified_address_is_not_trusted()
    {
        var opdracht = Aanmelding.Opdracht(Extern(("email_verified", "false")), Aanmelding.Google);

        opdracht.AdresBetrouwbaar.Should().BeFalse();
    }

    [Test]
    public void a_microsoft_sign_in_is_never_trusted_with_an_address()
    {
        var opdracht = Aanmelding.Opdracht(Extern(("email_verified", "true")), Aanmelding.Microsoft);

        opdracht.Login.Should().Be("microsoft:108");
        opdracht.AdresBetrouwbaar.Should().BeFalse();
    }

    [Test]
    public void a_sign_in_without_a_subject_has_no_login()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Email, "iemand@example.org")], "Extern"));

        Aanmelding.Opdracht(principal, Aanmelding.Google).Login.Should().BeEmpty();
    }

    [Test]
    public void the_cookie_names_the_account_it_was_made_for()
    {
        var gebruiker = new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne" };

        var principal = Aanmelding.Principal(gebruiker);

        Aanmelding.TryGebruiker(principal, out var gelezen).Should().BeTrue();
        gelezen.Should().Be(gebruiker.GebruikerId);
        principal.Identity!.Name.Should().Be("Sanne");
    }

    [Test]
    public void an_old_password_cookie_names_no_account()
    {
        var oud = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "kluskat")], "Cookies"));

        Aanmelding.TryGebruiker(oud, out _).Should().BeFalse();
    }

    private static ClaimsPrincipal Extern(params (string Type, string Waarde)[] extra)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, "108"),
            new Claim(ClaimTypes.Email, "iemand@example.org"),
            new Claim(ClaimTypes.GivenName, "Sanne"),
        };
        claims.AddRange(extra.Select(e => new Claim(e.Type == "email_verified" ? Aanmelding.GeverifieerdClaim : e.Type, e.Waarde)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Extern"));
    }
}
