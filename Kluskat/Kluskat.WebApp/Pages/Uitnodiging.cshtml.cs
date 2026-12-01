using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;

namespace Kluskat.WebApp.Pages;

/// <summary>
/// Where an invite link lands. Open to anyone: a stranger with an open link is welcomed and signs in
/// through it; someone already signed in can become a maatje; a spent link gets one friendly screen.
/// </summary>
[AllowAnonymous]
[EnableRateLimiting(Aanmelding.RateLimitPolicy)]
public sealed class UitnodigingModel(
    UitnodigingOphalenHandler ophalen,
    UitnodigingAannemenHandler aannemen,
    IAuthenticationSchemeProvider schemas,
    IWebHostEnvironment omgeving,
    ILogger<UitnodigingModel> logger) : PageModel
{
    /// <summary>The invite and its inviter.</summary>
    public UitnodigingOverzicht Uitnodiging { get; private set; } = new UitnodigingOverzicht();

    /// <summary>The providers that are configured, in the order to show them.</summary>
    public IReadOnlyList<string> Aanbieders { get; private set; } = [];

    /// <summary>Why the last action failed, if it did.</summary>
    public string Fout { get; private set; } = string.Empty;

    /// <summary>Whether the Development-only sign-in is offered.</summary>
    public bool Ontwikkeling => omgeving.IsDevelopment();

    /// <summary>Whether the link can still be used.</summary>
    public bool IsOpen => Uitnodiging.Status == UitnodigingStatus.Open;

    /// <summary>Whether someone is signed in.</summary>
    public bool IsAangemeld => User.Identity is { IsAuthenticated: true };

    /// <summary>Whether the signed-in account made this invite.</summary>
    public bool IsEigen => Aanmelding.TryGebruiker(User, out var gebruiker) && (Guid)(Uuid)gebruiker == Uitnodiging.Van;

    /// <summary>
    /// Where signing in through the link leads: a maatjes link is taken at sign-in, so to the klus
    /// screen; a housemate link back here, where nothing is shared before "Lijst delen".
    /// </summary>
    public string Terug => Uitnodiging.Huisgenoot ? $"/Uitnodiging/{Uitnodiging.Token}" : "/";

    /// <summary>The inviter's name, or a stand-in when it is unknown.</summary>
    public string VanNaam => string.IsNullOrWhiteSpace(Uitnodiging.VanNaam) ? "Je maatje" : Uitnodiging.VanNaam;

    /// <summary>Shows the invite.</summary>
    /// <param name="token">The token from the link.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(string token, CancellationToken cancellationToken)
        => await LadenAsync(token, cancellationToken);

    /// <summary>A signed-in account becomes the inviter's maatje.</summary>
    /// <param name="token">The token from the link.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The profile, or this page with the reason.</returns>
    public async Task<IActionResult> OnPostAannemenAsync(string token, CancellationToken cancellationToken)
    {
        if (!IsAangemeld)
        {
            return RedirectToPage(new { token });
        }

        var result = await aannemen.HandleAsync(new UitnodigingAannemen { Token = token }, cancellationToken);
        if (result.IsValid)
        {
            // Shared a list: straight to it. Became maatjes: the profile shows the new maatje.
            await LadenAsync(token, cancellationToken);
            return Uitnodiging.Huisgenoot ? RedirectToPage("/Index") : RedirectToPage("/Profiel");
        }

        Fout = string.Join(" ", result.Messages.Select(m => m.Message));
        logger.LogWarning("Uitnodiging aannemen afgewezen: {Reden}", Fout);
        await LadenAsync(token, cancellationToken);
        return Page();
    }

    private async Task LadenAsync(string token, CancellationToken cancellationToken)
    {
        var result = await ophalen.HandleAsync(new UitnodigingOphalen { Token = token }, cancellationToken);
        Uitnodiging = result.IsValid ? result.Value : new UitnodigingOverzicht { Token = token };

        var geregistreerd = (await schemas.GetAllSchemesAsync()).Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
        Aanbieders = [.. Aanmelding.Aanbieders.Where(geregistreerd.Contains)];
    }
}
