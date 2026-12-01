using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Kluskat.WebApp.Pages;

/// <summary>
/// Signing in, with Google or Microsoft. The provider's answer comes back here, is matched to an
/// account, and turns into Kluskat's own cookie, which lasts a year and slides, so the klus screen is
/// never more than one tap away.
/// </summary>
[AllowAnonymous]
[EnableRateLimiting(Aanmelding.RateLimitPolicy)]
public sealed class AanmeldenModel(
    AanmeldenHandler aanmelden,
    IAuthenticationSchemeProvider schemas,
    IWebHostEnvironment omgeving,
    IConfiguration configuration,
    ILogger<AanmeldenModel> logger) : PageModel
{
    /// <summary>The providers that are configured, in the order to show them.</summary>
    public IReadOnlyList<string> Aanbieders { get; private set; } = [];

    /// <summary>Where to go after signing in; always a local address.</summary>
    public string ReturnUrl { get; private set; } = "~/";

    /// <summary>Why the last attempt failed, if it did.</summary>
    public string Fout { get; private set; } = string.Empty;

    /// <summary>Whether the Development-only sign-in is offered.</summary>
    public bool Ontwikkeling => omgeving.IsDevelopment();

    /// <summary>The address the Development-only sign-in starts with: the owner's.</summary>
    public string OntwikkelAdres => configuration["Auth:Eigenaar"] ?? string.Empty;

    /// <summary>Shows the providers, or skips them when already signed in.</summary>
    /// <param name="returnUrl">Where to go afterwards.</param>
    /// <returns>The page, or the klus screen.</returns>
    public async Task<IActionResult> OnGetAsync(string returnUrl)
    {
        if (User.Identity is { IsAuthenticated: true })
        {
            return LocalRedirect("~/");
        }

        ReturnUrl = Lokaal(returnUrl);
        await AanbiedersLadenAsync();
        return Page();
    }

    /// <summary>Sends the visitor to a provider.</summary>
    /// <param name="aanbieder">The provider's scheme name.</param>
    /// <param name="returnUrl">Where to go after signing in.</param>
    /// <param name="uitnodiging">The token of the invite the visitor came through, if any.</param>
    /// <returns>A challenge to the provider.</returns>
    public async Task<IActionResult> OnPostExternAsync(string aanbieder, string returnUrl, string uitnodiging)
    {
        await AanbiedersLadenAsync();

        if (!Aanbieders.Contains(aanbieder, StringComparer.Ordinal))
        {
            return BadRequest();
        }

        var eigenschappen = new AuthenticationProperties
        {
            RedirectUri = Url.Page("/Aanmelden", "Terug", new { returnUrl = Lokaal(returnUrl) }) ?? "/Aanmelden",
        };
        eigenschappen.Items[Aanmelding.AanbiederSleutel] = aanbieder;
        if (!string.IsNullOrWhiteSpace(uitnodiging))
        {
            eigenschappen.Items[Aanmelding.UitnodigingSleutel] = uitnodiging;
        }

        return Challenge(eigenschappen, aanbieder);
    }

    /// <summary>The provider's answer: match it to an account and sign in.</summary>
    /// <param name="returnUrl">Where to go after signing in.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The return address, or this page with the reason it did not work.</returns>
    public async Task<IActionResult> OnGetTerugAsync(string returnUrl, CancellationToken cancellationToken)
    {
        var antwoord = await HttpContext.AuthenticateAsync(Aanmelding.ExternSchema);
        await HttpContext.SignOutAsync(Aanmelding.ExternSchema);

        if (!antwoord.Succeeded || antwoord.Principal is null)
        {
            return await AfwijzenAsync("Aanmelden is niet gelukt. Probeer het opnieuw.", returnUrl);
        }

        var items = antwoord.Properties?.Items ?? new Dictionary<string, string?>();
        var aanbieder = items.TryGetValue(Aanmelding.AanbiederSleutel, out var naam) ? naam ?? string.Empty : string.Empty;
        var uitnodiging = items.TryGetValue(Aanmelding.UitnodigingSleutel, out var token) ? token ?? string.Empty : string.Empty;
        return await InloggenAsync(Aanmelding.Opdracht(antwoord.Principal, aanbieder) with { Uitnodiging = uitnodiging }, returnUrl, cancellationToken);
    }

    /// <summary>Development only: sign in as an address, as if Google vouched for it.</summary>
    /// <param name="email">The address.</param>
    /// <param name="uitnodiging">The token of the invite to sign in through, if any.</param>
    /// <param name="returnUrl">Where to go after signing in.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The klus screen, this page with a reason, or 404 outside Development.</returns>
    public async Task<IActionResult> OnPostOntwikkelingAsync(string email, string uitnodiging, string returnUrl, CancellationToken cancellationToken)
    {
        if (!omgeving.IsDevelopment())
        {
            return NotFound();
        }

        return await InloggenAsync(Aanmelding.Ontwikkelaar(email) with { Uitnodiging = uitnodiging ?? string.Empty }, returnUrl, cancellationToken);
    }

    /// <summary>Signs out on this device.</summary>
    /// <returns>The sign-in page.</returns>
    public async Task<IActionResult> OnPostAfmeldenAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage();
    }

    private async Task<IActionResult> InloggenAsync(Aanmelden opdracht, string returnUrl, CancellationToken cancellationToken)
    {
        var result = await aanmelden.HandleAsync(opdracht, cancellationToken);

        if (!result.IsValid)
        {
            return await AfwijzenAsync(string.Join(" ", result.Messages.Select(m => m.Message)), returnUrl);
        }

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            Aanmelding.Principal(result.Value),
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = true });

        logger.LogInformation("Aangemeld: {GebruikerId} vanaf {Adres}.", result.Value.Id, HttpContext.Connection.RemoteIpAddress);

        // A new account first picks its animal and name.
        return result.Value.MoetKiezen ? RedirectToPage("/Welkom") : LocalRedirect(Lokaal(returnUrl));
    }

    private async Task<IActionResult> AfwijzenAsync(string fout, string returnUrl)
    {
        Fout = fout;
        ReturnUrl = Lokaal(returnUrl);
        await AanbiedersLadenAsync();
        return Page();
    }

    private async Task AanbiedersLadenAsync()
    {
        var geregistreerd = (await schemas.GetAllSchemesAsync()).Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
        Aanbieders = [.. Aanmelding.Aanbieders.Where(geregistreerd.Contains)];
    }

    private string Lokaal(string returnUrl) => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "~/";
}
