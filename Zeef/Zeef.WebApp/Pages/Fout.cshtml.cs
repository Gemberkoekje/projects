namespace Zeef.WebApp.Pages;

/// <summary>Where an unexpected error lands outside Development; the details are in the log.</summary>
[AllowAnonymous]
public sealed class FoutModel : PageModel
{
    /// <summary>Shows the page.</summary>
    public void OnGet()
    {
        // Nothing to load.
    }
}
