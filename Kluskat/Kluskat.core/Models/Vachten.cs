namespace Kluskat.core.Models;

/// <summary>Which coats each animal can have, and what happens to the coat when someone switches animal.</summary>
public static class Vachten
{
    private static readonly Vacht[] Kat = [Vacht.Rood, Vacht.Grijs, Vacht.Zwart, Vacht.Wit, Vacht.Lapjes];
    private static readonly Vacht[] Konijn = [Vacht.Grijs, Vacht.Bruin, Vacht.Zwart, Vacht.Wit, Vacht.Wildkleur];

    /// <summary>The coats an animal can have, its default first.</summary>
    /// <param name="dier">The animal; not chosen counts as the cat.</param>
    /// <returns>Five coats.</returns>
    public static IReadOnlyList<Vacht> VoorDier(Dier dier) => dier == Dier.Konijn ? Konijn : Kat;

    /// <summary>An animal's default coat: what it had before there was a choice.</summary>
    /// <param name="dier">The animal.</param>
    /// <returns>Ginger for the cat, grey for the rabbit.</returns>
    public static Vacht Standaard(Dier dier) => VoorDier(dier)[0];

    /// <summary>Whether an animal can have a coat.</summary>
    /// <param name="dier">The animal.</param>
    /// <param name="vacht">The coat.</param>
    /// <returns><see langword="true"/> when it is one of the animal's five.</returns>
    public static bool Past(Dier dier, Vacht vacht) => VoorDier(dier).Contains(vacht);

    /// <summary>The coat to draw: the chosen one, or the animal's default when none (or another animal's) was chosen.</summary>
    /// <param name="dier">The animal.</param>
    /// <param name="vacht">The stored coat.</param>
    /// <returns>A coat the animal can have.</returns>
    public static Vacht Van(Dier dier, Vacht vacht) => Past(dier, vacht) ? vacht : Standaard(dier);

    /// <summary>The coat after switching animal: kept when the new animal has it too, its default otherwise.</summary>
    /// <param name="nieuw">The new animal.</param>
    /// <param name="huidig">The current coat.</param>
    /// <returns>A coat the new animal can have.</returns>
    public static Vacht NaWissel(Dier nieuw, Vacht huidig) => Van(nieuw, huidig);
}
