using Microsoft.Extensions.Configuration;

namespace Kluskat.WebApp.Pages;

/// <summary>The terms of use, in Dutch and English. Google's consent screen links here, so it is open to anyone.</summary>
[AllowAnonymous]
public sealed class VoorwaardenModel(IConfiguration configuration) : PageModel
{
    /// <summary>Where to send questions: the owner's address, from configuration, so it stays out of the source.</summary>
    public string Contact => configuration["Auth:Eigenaar"] ?? string.Empty;

    /// <summary>Shows the page.</summary>
    public void OnGet()
    {
        // Static content.
    }
}
