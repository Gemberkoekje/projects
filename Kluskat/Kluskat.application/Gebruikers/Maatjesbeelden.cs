namespace Kluskat.application.Gebruikers;

/// <summary>What one account sees of a maatje: who they are, how far they got, and what they did lately.</summary>
public sealed record MaatjeBeeld
{
    /// <summary>The maatje's account.</summary>
    public Gebruiker Maatje { get; init; } = new Gebruiker();

    /// <summary>Their score now: level, form, this week's count.</summary>
    public Spelstand Stand { get; init; } = Spelstand.Begin;

    /// <summary>What their animal wears.</summary>
    public Accessoire Accessoire { get; init; }

    /// <summary>What they did on the klus screen in the last <see cref="Maatjesbeelden.Venster"/>, newest first.</summary>
    public IReadOnlyList<Voltooiing> Recent { get; init; } = [];
}

/// <summary>
/// Builds a <see cref="MaatjeBeeld"/> through <see cref="IMaatjeInzage"/>. Callers check the pair
/// first: this is the only way one household sees another's completions.
/// </summary>
public sealed class Maatjesbeelden(IGebruikerStore gebruikers, IMaatjeInzage inzage)
{
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly IMaatjeInzage inzage = inzage ?? throw new ArgumentNullException(nameof(inzage));

    /// <summary>How far back a maatje's done klussen are shown and can be cheered.</summary>
    public static TimeSpan Venster { get; } = TimeSpan.FromDays(7);

    /// <summary>A maatje as the current account sees them.</summary>
    /// <param name="maatje">The maatje's account; the caller has checked the pair.</param>
    /// <param name="nu">The current moment (UTC).</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The picture, or a message when the account is gone.</returns>
    public async Task<Result<MaatjeBeeld>> BeeldAsync(GebruikerId maatje, DateTime nu, CancellationToken cancellationToken = default)
    {
        var gebruiker = await gebruikers.LadenAsync(maatje, cancellationToken);
        if (!gebruiker.IsValid)
        {
            return Result.WithMessages<MaatjeBeeld>(gebruiker.Messages);
        }

        var log = await inzage.VoltooiingenAsync(maatje, cancellationToken);
        var profiel = await inzage.ProfielAsync(maatje, cancellationToken);

        // The rooms only matter for a trophy; a maatje sees the level and this week's count.
        var stand = Spelregels.Bereken(log, [], nu);

        return new MaatjeBeeld
        {
            Maatje = gebruiker.Value,
            Stand = stand,
            Accessoire = stand.Accessoires().Contains(profiel.Accessoire) ? profiel.Accessoire : Accessoire.None,
            Recent = [.. log.Where(v => v.Op <= nu && nu - v.Op <= Venster).OrderByDescending(v => v.Op)],
        };
    }
}
