namespace Kluskat.WebApp.Pages;

/// <summary>
/// The public home page: what Kluskat is, with the way in and the policies. Google's consent screen
/// links here, so it is open to anyone.
/// </summary>
[AllowAnonymous]
public sealed class OverModel : PageModel
{
    /// <summary>Shows the page.</summary>
    public void OnGet()
    {
        // Static content.
    }
}
