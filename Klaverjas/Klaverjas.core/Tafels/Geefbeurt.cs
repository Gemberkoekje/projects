namespace Klaverjas.core.Tafels;

/// <summary>
/// Who deals and who must play, hand by hand, by place at the table and not by seat number: the two
/// opponents may sit either way round, so a number can point at the wrong one (Dad, 2026-12-23). The
/// same directions as the arrows on his own form.
/// </summary>
public static class Geefbeurt
{
    /// <summary>Clockwise from the writer's left; it starts again every four hands.</summary>
    private static readonly IReadOnlyList<Plek> Klokrond = [Plek.Links, Plek.Overkant, Plek.Rechts, Plek.Schrijver];

    /// <summary>Who deals a hand: hand 1 the one to the writer's left, then clockwise (Dad, 2026-11-25; dealing 3-2-3 clockwise, his rules).</summary>
    /// <param name="spel">The hand (1–16).</param>
    /// <returns>The dealer's place.</returns>
    public static Plek Gever(int spel) => Klokrond[(spel - 1) % 4];

    /// <summary>Who must play a hand: the one to the dealer's left, so hand 1 the writer's partner (Dad, Q15 and 2026-11-25).</summary>
    /// <param name="spel">The hand (1–16).</param>
    /// <returns>The player's place.</returns>
    public static Plek Speler(int spel) => Klokrond[spel % 4];
}
