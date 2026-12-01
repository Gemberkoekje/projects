using Kluskat.infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Kluskat.WebApp.Pages;

/// <summary>
/// "Wie helpt jou?": an invited account's first visit. It picks a cat or a rabbit and the name Kluskat
/// calls it by, gets its starter list, and lands on its first klus.
/// </summary>
public sealed class WelkomModel(
    WelkomAfrondenHandler afronden,
    StartvullingService startvulling,
    ILogger<WelkomModel> logger) : PageModel
{
    /// <summary>The name, prefilled with the provider's first name.</summary>
    [BindProperty]
    public string Naam { get; set; } = string.Empty;

    /// <summary>The chosen animal.</summary>
    [BindProperty]
    public Dier Dier { get; set; }

    /// <summary>Why the last attempt failed, if it did.</summary>
    public string Fout { get; private set; } = string.Empty;

    /// <summary>Shows the choice, or skips it once made.</summary>
    /// <returns>The page, or the klus screen.</returns>
    public IActionResult OnGet()
    {
        if (!Aanmelding.MoetKiezen(User))
        {
            return RedirectToPage("/Index");
        }

        Naam = User.Identity?.Name ?? string.Empty;
        return Page();
    }

    /// <summary>Stores the choice, seeds the starter list and renews the sign-in so it knows the animal.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The klus screen, or this page with the reason.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var result = await afronden.HandleAsync(new WelkomAfronden { Naam = Naam, Dier = Dier }, cancellationToken);

        if (!result.IsValid)
        {
            Fout = string.Join(" ", result.Messages.Select(m => m.Message));
            return Page();
        }

        // Not the request's token: a phone that drops the request (or a second tap on Beginnen) must
        // not cut the seed off halfway. The first welcome did, and left 16 of 27 klussen.
        await startvulling.StarterlijstAsync(CancellationToken.None);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            Aanmelding.Principal(result.Value),
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = true });

        logger.LogInformation("Welkom afgerond voor {GebruikerId}.", result.Value.Id);
        return RedirectToPage("/Index");
    }
}
