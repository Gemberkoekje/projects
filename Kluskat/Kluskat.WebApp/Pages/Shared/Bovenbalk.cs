namespace Kluskat.WebApp.Pages;

/// <summary>
/// The bar at the top of the klus screen, the win screen and "Klaar voor nu": the level badge (to the
/// profile), the streak and the maatjes button. On every screen you land on after a klus, so the
/// profile and the maatjes never sit behind "Nog eentje".
/// </summary>
public sealed record Bovenbalk
{
    /// <summary>The score: level, progress and streak.</summary>
    public Kluskat.application.Spel.Spelstand Spelstand { get; init; } = Kluskat.application.Spel.Spelstand.Begin;

    /// <summary>The maatjes button: who, and whether there is something new to cheer.</summary>
    public Maatjesbalk Maatjes { get; init; } = new Maatjesbalk();
}
