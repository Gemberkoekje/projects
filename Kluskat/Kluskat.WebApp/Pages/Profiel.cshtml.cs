using Kluskat.application.Spel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Kluskat.WebApp.Pages;

/// <summary>
/// The cat's corner: level, streak, the wardrobe and the trophy shelf. Every number here counts what
/// was done; the page has nothing to say about what is left.
/// </summary>
public sealed class ProfielModel(
    ProfielOphalenHandler ophalen,
    AccessoireKiezenHandler kiezen,
    MaatjesOphalenHandler maatjes,
    UitnodigingMakenHandler uitnodigen,
    UitnodigingIntrekkenHandler intrekken,
    UiterlijkKiezenHandler uiterlijk,
    ZelfKiezenInstellenHandler zelfKiezen,
    HuisgenotenOphalenHandler huisgenoten,
    ILogger<ProfielModel> logger) : PageModel
{
    /// <summary>The score and the look.</summary>
    public Profieloverzicht Profiel { get; private set; } = new Profieloverzicht();

    /// <summary>The maatjes card: the maatjes and the open invite.</summary>
    public Maatjesoverzicht Maatjes { get; private set; } = new Maatjesoverzicht();

    /// <summary>The "Huisgenoten" card: who shares the list, and the open housemate link.</summary>
    public Huisgenotenkaart Huisgenoten { get; private set; } = new Huisgenotenkaart();

    /// <summary>The open invite as a full link, ready to send.</summary>
    public string UitnodigingLink => Maatjes.HeeftOpenUitnodiging ? Link(Maatjes.OpenUitnodiging) : string.Empty;

    /// <summary>The open housemate link as a full link, ready to send.</summary>
    public string HuisgenootLink => Huisgenoten.HeeftOpenUitnodiging ? Link(Huisgenoten.OpenUitnodiging) : string.Empty;

    /// <summary>A one-off message after a failed choice, carried over the redirect.</summary>
    [TempData]
    public string Melding { get; set; } = string.Empty;

    /// <summary>Every accessory with the level that unlocks it, plus "nothing" first.</summary>
    public IReadOnlyList<(int Level, Accessoire Accessoire)> Kast { get; } = [(1, Accessoire.None), .. Spelregels.Garderobe];

    /// <summary>Every achievement there is, earned or not.</summary>
    public IReadOnlyList<Trofee> AlleTrofeeen { get; } = Trofeeen.Alle;

    /// <summary>Shows the profile.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var result = await ophalen.HandleAsync(new ProfielOphalen(), cancellationToken);

        if (result.IsValid)
        {
            Profiel = result.Value;
        }

        var kaart = await maatjes.HandleAsync(new MaatjesOphalen(), cancellationToken);

        if (kaart.IsValid)
        {
            Maatjes = kaart.Value;
        }

        var huis = await huisgenoten.HandleAsync(new HuisgenotenOphalen(), cancellationToken);

        if (huis.IsValid)
        {
            Huisgenoten = huis.Value;
        }
    }

    /// <summary>Makes (or shows again) the invite link.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page again, with the link.</returns>
    public async Task<IActionResult> OnPostUitnodigenAsync(CancellationToken cancellationToken)
    {
        var result = await uitnodigen.HandleAsync(new UitnodigingMaken(), cancellationToken);
        return Terug(result.IsValid ? Result.OK : Result.WithMessages(result.Messages), "Uitnodigen");
    }

    /// <summary>Makes (or shows again) the housemate link.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page again, with the link.</returns>
    public async Task<IActionResult> OnPostHuisgenootUitnodigenAsync(CancellationToken cancellationToken)
    {
        var result = await uitnodigen.HandleAsync(new UitnodigingMaken { Huisgenoot = true }, cancellationToken);
        return Terug(result.IsValid ? Result.OK : Result.WithMessages(result.Messages), "Huisgenoot uitnodigen");
    }

    /// <summary>Withdraws an open invite.</summary>
    /// <param name="token">The invite.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page again.</returns>
    public async Task<IActionResult> OnPostIntrekkenAsync(string token, CancellationToken cancellationToken)
    {
        var result = await intrekken.HandleAsync(new UitnodigingIntrekken { Token = token }, cancellationToken);
        return Terug(result, "Intrekken");
    }

    /// <summary>Dresses the cat.</summary>
    /// <param name="accessoire">What to wear.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page again.</returns>
    public async Task<IActionResult> OnPostAantrekkenAsync(Accessoire accessoire, CancellationToken cancellationToken)
    {
        var result = await kiezen.HandleAsync(new AccessoireKiezen { Accessoire = accessoire }, cancellationToken);
        return Terug(result, $"Aantrekken van {accessoire}");
    }

    /// <summary>One klus at a time, or "Laat me kiezen".</summary>
    /// <param name="aan">Whether the klus screen offers a choice.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page again.</returns>
    public async Task<IActionResult> OnPostZelfKiezenAsync(bool aan, CancellationToken cancellationToken)
    {
        var result = await zelfKiezen.HandleAsync(new ZelfKiezenInstellen { Aan = aan }, cancellationToken);
        return Terug(result, "Zelf kiezen");
    }

    /// <summary>Switches between cat and rabbit.</summary>
    /// <param name="dier">The animal.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page again, with the new animal.</returns>
    public Task<IActionResult> OnPostDierAsync(Dier dier, CancellationToken cancellationToken)
        => UiterlijkAsync(new UiterlijkKiezen { Dier = dier }, cancellationToken);

    /// <summary>Picks another coat for the current animal.</summary>
    /// <param name="vacht">The coat.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>This page again, with the new coat.</returns>
    public Task<IActionResult> OnPostVachtAsync(Vacht vacht, CancellationToken cancellationToken)
        => UiterlijkAsync(new UiterlijkKiezen { Vacht = vacht }, cancellationToken);

    private async Task<IActionResult> UiterlijkAsync(UiterlijkKiezen opdracht, CancellationToken cancellationToken)
    {
        var result = await uiterlijk.HandleAsync(opdracht, cancellationToken);
        if (!result.IsValid)
        {
            return Terug(Result.WithMessages(result.Messages), "Uiterlijk kiezen");
        }

        // The animal and coat travel in the sign-in cookie, so it is renewed with them.
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            Aanmelding.Principal(result.Value),
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = true });

        return RedirectToPage();
    }

    private string Link(Uitnodiging uitnodiging)
        => Url.Page("/Uitnodiging", pageHandler: null, values: new { token = uitnodiging.Id }, protocol: Request.Scheme) ?? string.Empty;

    private RedirectToPageResult Terug(Result result, string actie)
    {
        if (!result.IsValid)
        {
            Melding = string.Join(" ", result.Messages.Select(m => m.Message));
            logger.LogWarning("{Actie} afgewezen: {Reden}", actie, Melding);
        }

        return RedirectToPage();
    }

    /// <summary>Whether an achievement has been earned.</summary>
    /// <param name="trofee">The achievement.</param>
    /// <returns><see langword="true"/> when it is on the shelf.</returns>
    public bool Behaald(Trofee trofee) => Profiel.Spelstand.Trofeeen.Any(t => t.Id == trofee.Id);
}
