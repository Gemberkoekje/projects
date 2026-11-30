using Microsoft.Extensions.Configuration;

namespace Kluskat.WebApp.Pages;

/// <summary>
/// The privacy policy, in Dutch and English. Google's consent screen links here, so it is open to
/// anyone. It describes what the app really keeps: change it together with the app.
/// </summary>
[AllowAnonymous]
public sealed class PrivacyModel(IConfiguration configuration) : PageModel
{
    /// <summary>Where to send questions and requests: the owner's address, from configuration, so it stays out of the source.</summary>
    public string Contact => configuration["Auth:Eigenaar"] ?? string.Empty;

    /// <summary>Shows the page.</summary>
    public void OnGet()
    {
        // Static content.
    }
}
