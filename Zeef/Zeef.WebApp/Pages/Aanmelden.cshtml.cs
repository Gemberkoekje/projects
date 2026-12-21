using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;

namespace Zeef.WebApp.Pages;

/// <summary>
/// Zeef's one password. A match signs this device in for a year (sliding); a miss says so and is
/// logged with the address, and the page is rate limited.
/// </summary>
[AllowAnonymous]
[EnableRateLimiting(Aanmelding.RateLimitPolicy)]
public sealed class AanmeldenModel(IConfiguration configuration, ILogger<AanmeldenModel> logger) : PageModel
{
    private readonly IConfiguration configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    private readonly ILogger<AanmeldenModel> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>What was typed.</summary>
    [BindProperty]
    public string Wachtwoord { get; set; } = string.Empty;

    /// <summary>Where to go afterwards; always a local address.</summary>
    [BindProperty(SupportsGet = true)]
    public string ReturnUrl { get; set; } = string.Empty;

    /// <summary>Why the last attempt failed, if it did.</summary>
    public string Fout { get; private set; } = string.Empty;

    /// <summary>Shows the form, or skips it when this device is signed in.</summary>
    /// <returns>The page, or the return address.</returns>
    public IActionResult OnGet() => User.Identity is { IsAuthenticated: true } ? LocalRedirect(Lokaal(ReturnUrl)) : Page();

    /// <summary>Checks the password and signs in.</summary>
    /// <returns>The return address, or the page with a message.</returns>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!Aanmelding.Klopt(Wachtwoord ?? string.Empty, configuration["Auth:Password"] ?? string.Empty))
        {
            logger.LogWarning("Wrong password from {Address}", HttpContext.Connection.RemoteIpAddress);
            Fout = "Dat wachtwoord klopt niet.";
            Wachtwoord = string.Empty;
            return Page();
        }

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            Aanmelding.Principal(),
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = true });

        logger.LogInformation("Signed in from {Address}", HttpContext.Connection.RemoteIpAddress);
        return LocalRedirect(Lokaal(ReturnUrl));
    }

    private string Lokaal(string returnUrl) => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "~/";
}
