using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using System.Globalization;
using System.Security.Claims;

namespace Kluskat.WebApp;

/// <summary>
/// The sign-in plumbing shared by <c>Program.cs</c> and the sign-in page: scheme and claim names, the
/// cookie's principal, and turning a provider's claims into an <see cref="Aanmelden"/> command.
/// </summary>
internal static class Aanmelding
{
    /// <summary>The short-lived cookie that holds a provider's answer until the sign-in page has read it.</summary>
    internal const string ExternSchema = "Extern";

    /// <summary>The claim in the sign-in cookie that names the account, and with it the household.</summary>
    internal const string GebruikerClaim = "kluskat:gebruiker";

    /// <summary>Google's "this address is verified", mapped from its user info.</summary>
    internal const string GeverifieerdClaim = "kluskat:email_geverifieerd";

    /// <summary>The challenge property that remembers which provider was asked.</summary>
    internal const string AanbiederSleutel = "kluskat:aanbieder";

    /// <summary>The challenge property that carries an invite's token through the provider.</summary>
    internal const string UitnodigingSleutel = "kluskat:uitnodiging";

    /// <summary>
    /// The claim with the account's animal, so every page (and the layout's manifest) knows it
    /// without a lookup. Written when signing in and again when the animal is chosen.
    /// </summary>
    internal const string DierClaim = "kluskat:dier";

    /// <summary>The claim with the coat of the account's animal, written alongside <see cref="DierClaim"/>.</summary>
    internal const string VachtClaim = "kluskat:vacht";

    /// <summary>The Google scheme.</summary>
    internal const string Google = GoogleDefaults.AuthenticationScheme;

    /// <summary>The Microsoft scheme.</summary>
    internal const string Microsoft = MicrosoftAccountDefaults.AuthenticationScheme;

    /// <summary>The rate-limit policy on the sign-in page.</summary>
    internal const string RateLimitPolicy = "aanmelden";

    /// <summary>How long a sign-in lasts without use.</summary>
    internal static TimeSpan Geldigheid { get; } = TimeSpan.FromDays(365);

    /// <summary>The external providers, in the order the sign-in page shows them.</summary>
    internal static IReadOnlyList<string> Aanbieders { get; } = [Google, Microsoft];

    /// <summary>Reads the account from a signed-in principal.</summary>
    /// <param name="principal">The request's user.</param>
    /// <param name="gebruiker">The account, when there is one.</param>
    /// <returns><see langword="true"/> for a sign-in that names an account.</returns>
    internal static bool TryGebruiker(ClaimsPrincipal principal, out GebruikerId gebruiker)
    {
        gebruiker = GebruikerId.Empty;
        var waarde = principal?.FindFirstValue(GebruikerClaim);

        if (waarde is null || !Guid.TryParse(waarde, out var id) || id == Guid.Empty)
        {
            return false;
        }

        gebruiker = GebruikerId.Create((Uuid)id);
        return true;
    }

    /// <summary>The principal that goes into the year-long sign-in cookie.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <returns>A principal with the account and a display name.</returns>
    internal static ClaimsPrincipal Principal(Gebruiker gebruiker)
    {
        ArgumentNullException.ThrowIfNull(gebruiker);

        var naam = string.IsNullOrWhiteSpace(gebruiker.Naam) ? gebruiker.Email : gebruiker.Naam;
        var identiteit = new ClaimsIdentity(
            [
                new Claim(GebruikerClaim, gebruiker.Id.ToString("D", CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, naam),
                new Claim(DierClaim, gebruiker.Dier.ToString()),
                new Claim(VachtClaim, gebruiker.Vacht.ToString()),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);

        return new ClaimsPrincipal(identiteit);
    }

    /// <summary>The signed-in account's animal.</summary>
    /// <param name="principal">The request's user.</param>
    /// <returns>The rabbit when chosen; the cat otherwise, including for cookies from before the choice existed.</returns>
    internal static Dier Dier(ClaimsPrincipal principal)
        => Enum.TryParse<Dier>(principal?.FindFirstValue(DierClaim), out var dier) && dier == core.Enums.Dier.Konijn
            ? core.Enums.Dier.Konijn
            : core.Enums.Dier.Kat;

    /// <summary>The coat of the signed-in account's animal.</summary>
    /// <param name="principal">The request's user.</param>
    /// <returns>The chosen coat; <see cref="core.Enums.Vacht.None"/> (the animal's default) when there is none.</returns>
    internal static Vacht Vacht(ClaimsPrincipal principal)
        => Enum.TryParse<Vacht>(principal?.FindFirstValue(VachtClaim), out var vacht) ? vacht : core.Enums.Vacht.None;

    /// <summary>Whether the signed-in account still has to pick its animal: an invited account's first visit.</summary>
    /// <param name="principal">The request's user.</param>
    /// <returns><see langword="true"/> when the cookie says the animal is not chosen yet.</returns>
    internal static bool MoetKiezen(ClaimsPrincipal principal)
        => principal?.FindFirstValue(DierClaim) == nameof(core.Enums.Dier.None);

    /// <summary>Turns a provider's answer into the sign-in command.</summary>
    /// <param name="principal">What the provider said, from the external cookie.</param>
    /// <param name="aanbieder">The provider's scheme name.</param>
    /// <returns>The command; its login is empty when the provider gave no subject.</returns>
    internal static Aanmelden Opdracht(ClaimsPrincipal principal, string aanbieder)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var onderwerp = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var geverifieerd = principal.FindAll(GeverifieerdClaim).Any(c => bool.TryParse(c.Value, out var ja) && ja);

        return new Aanmelden
        {
            Login = string.IsNullOrWhiteSpace(onderwerp) || string.IsNullOrWhiteSpace(aanbieder)
                ? string.Empty
                : $"{aanbieder.ToLowerInvariant()}:{onderwerp}",
            Email = principal.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
            Naam = principal.FindFirstValue(ClaimTypes.GivenName) ?? principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty,

            // Only Google vouches for an address; a Microsoft account can carry anyone's.
            AdresBetrouwbaar = aanbieder == Google && geverifieerd,
        };
    }

    /// <summary>The Development-only sign-in: as if Google vouched for the typed address.</summary>
    /// <param name="email">The address.</param>
    /// <returns>The command.</returns>
    internal static Aanmelden Ontwikkelaar(string email)
    {
        var adres = (email ?? string.Empty).Trim();

        return new Aanmelden
        {
            Login = adres.Length == 0 ? string.Empty : $"ontwikkeling:{adres.ToLowerInvariant()}",
            Email = adres,
            Naam = adres.Split('@')[0],
            AdresBetrouwbaar = true,
        };
    }

    /// <summary>
    /// Turns away a cookie that names no account: the password sign-in of the one-user days. The
    /// request then counts as anonymous, and the fallback policy sends it to the sign-in page.
    /// </summary>
    /// <param name="context">The cookie handler's context.</param>
    /// <returns>A task that completes once checked.</returns>
    internal static Task ControlerenAsync(CookieValidatePrincipalContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return AfwijzenAlsOudAsync(context);
    }

    private static async Task AfwijzenAlsOudAsync(CookieValidatePrincipalContext context)
    {
        if (context.Principal is null || !TryGebruiker(context.Principal, out _))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
