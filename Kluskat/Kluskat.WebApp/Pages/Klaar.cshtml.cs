namespace Kluskat.WebApp.Pages;

/// <summary>"Klaar voor nu": permission to stop. The top bar stays, so the profile and the maatjes are one tap away without asking for another klus.</summary>
public sealed class KlaarModel(ProfielOphalenHandler profiel, MaatjesBalkOphalenHandler balk) : PageModel
{
    /// <summary>The cat's look and the score.</summary>
    public Profieloverzicht Profiel { get; private set; } = new Profieloverzicht();

    /// <summary>The maatjes button in the top bar.</summary>
    public Maatjesbalk Balk { get; private set; } = new Maatjesbalk();

    /// <summary>Shows the sleeping cat.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var result = await profiel.HandleAsync(new ProfielOphalen(), cancellationToken);

        if (result.IsValid)
        {
            Profiel = result.Value;
        }

        var maatjes = await balk.HandleAsync(new MaatjesBalkOphalen(), cancellationToken);

        if (maatjes.IsValid)
        {
            Balk = maatjes.Value;
        }
    }
}
