namespace Kluskat.WebApp.Pages;

/// <summary>
/// The confirmation before two housemates stop sharing a list (DESIGN.md §10.2): "Stoppen met delen"
/// from the one who shares, "… hoort er niet meer bij" from the one whose list it is.
/// </summary>
public sealed class DelenStoppenModel(HuisgenotenOphalenHandler ophalen, DelenStoppenHandler stoppen, ILogger<DelenStoppenModel> logger) : PageModel
{
    /// <summary>The housemate.</summary>
    public Huisgenootoverzicht Huisgenoot { get; private set; } = new Huisgenootoverzicht();

    /// <summary>Whether you share their list (and get your own back), rather than they yours.</summary>
    public bool DeeltLijstVanAnder { get; private set; }

    /// <summary>A one-off message for the profile, carried over the redirect.</summary>
    [TempData]
    public string Melding { get; set; } = string.Empty;

    /// <summary>Asks to confirm.</summary>
    /// <param name="id">The housemate's account.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The question, or the profile when the two share no list.</returns>
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        var kaart = await ophalen.HandleAsync(new HuisgenotenOphalen(), cancellationToken);
        var huisgenoot = kaart.IsValid ? kaart.Value.Huisgenoten.FirstOrDefault(h => h.Id == id) : null;

        if (huisgenoot is null)
        {
            return RedirectToPage("/Profiel");
        }

        Huisgenoot = huisgenoot;
        DeeltLijstVanAnder = kaart.Value.DeeltLijstVanAnder;
        return Page();
    }

    /// <summary>Stops sharing.</summary>
    /// <param name="id">The housemate's account.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The profile.</returns>
    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await stoppen.HandleAsync(new DelenStoppen { Huisgenoot = GebruikerId.Create((Uuid)id) }, cancellationToken);

        if (!result.IsValid)
        {
            Melding = string.Join(" ", result.Messages.Select(m => m.Message));
            logger.LogWarning("Stoppen met delen afgewezen: {Reden}", Melding);
        }

        return RedirectToPage("/Profiel");
    }
}
