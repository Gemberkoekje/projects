namespace Kluskat.application.Kiezen;

/// <summary>
/// Picks the one klus to show. Pure: everything it needs comes in as arguments, so the whole rule
/// set is unit-tested without a database.
/// </summary>
/// <remarks>
/// <para>
/// The most urgent klus goes first (<see cref="Urgentie"/>): the one furthest behind relative to
/// its own interval, so a weekly klus a week late outranks a yearly klus a week late. Done less
/// often than the list asks, every klus stretches by the same factor.
/// </para>
/// <para>
/// Except a klus the app has never seen done. Its "last done" is only the staggered start, so it
/// counts as a weekly klus that became due on its staggered day, and competes on days waited with
/// the weekly ones. Something nobody remembers doing comes before vacuuming the kitchen again; after
/// its first Gedaan it keeps its own interval like the rest.
/// </para>
/// <para>
/// The order is deterministic on purpose. A skipped klus is not punished or reshuffled; it is only
/// hidden for the skip window, and when that wears off it is simply the most urgent klus again.
/// </para>
/// </remarks>
public static class KlusKiezer
{
    /// <summary>The interval, in days, a klus counts as until the app has seen it done once.</summary>
    public const int NooitGedaanIntervalDagen = 7;

    /// <summary>How many klussen "Laat me kiezen" offers at most.</summary>
    public const int AantalOpties = 3;

    /// <summary>
    /// How urgent a klus is: the time since it was last done, in its own intervals (1.0 is exactly
    /// due, 2.0 a whole interval late). A klus never done counts as a weekly klus that became due at
    /// its <see cref="KlusOverzicht.VolgendeKeer"/>.
    /// </summary>
    /// <param name="klus">The klus.</param>
    /// <param name="nu">The current moment (UTC).</param>
    /// <returns>Higher is more urgent; below 1.0 the klus is not due yet.</returns>
    public static double Urgentie(KlusOverzicht klus, DateTime nu)
    {
        ArgumentNullException.ThrowIfNull(klus);

        return klus.OoitGedaan
            ? (nu - klus.LaatstGedaan).TotalDays / klus.IntervalDagen
            : 1 + ((nu - klus.VolgendeKeer).TotalDays / NooitGedaanIntervalDagen);
    }

    /// <summary>Picks a klus.</summary>
    /// <param name="klussen">Every active klus.</param>
    /// <param name="sessie">The current skip window (already checked for expiry).</param>
    /// <param name="nu">The current moment (UTC).</param>
    /// <param name="vooruit">Whether the user asked to get ahead: offer a klus that is not due yet.</param>
    /// <returns>What to show.</returns>
    public static Keuze Kies(IEnumerable<KlusOverzicht> klussen, Sessie sessie, DateTime nu, bool vooruit)
        => Kies(klussen, sessie, nu, vooruit, 1);

    /// <summary>Picks a klus, or the klussen to choose from.</summary>
    /// <param name="klussen">Every active klus.</param>
    /// <param name="sessie">The current skip window (already checked for expiry).</param>
    /// <param name="nu">The current moment (UTC).</param>
    /// <param name="vooruit">Whether the user asked to get ahead: offer klussen that are not due yet.</param>
    /// <param name="aantal">How many to offer: 1 for one at a time, <see cref="AantalOpties"/> for "Laat me kiezen".</param>
    /// <returns>What to show.</returns>
    public static Keuze Kies(IEnumerable<KlusOverzicht> klussen, Sessie sessie, DateTime nu, bool vooruit, int aantal)
        => Kies(klussen, sessie, nu, vooruit, aantal, new Dictionary<Guid, string>());

    /// <summary>Picks a klus, or the klussen to choose from, around what is held for a housemate.</summary>
    /// <param name="klussen">Every active klus.</param>
    /// <param name="sessie">The current skip window (already checked for expiry).</param>
    /// <param name="nu">The current moment (UTC).</param>
    /// <param name="vooruit">Whether the user asked to get ahead: offer klussen that are not due yet.</param>
    /// <param name="aantal">How many to offer: 1 for one at a time, <see cref="AantalOpties"/> for "Laat me kiezen".</param>
    /// <param name="bezig">
    /// The klussen held for a housemate (DESIGN.md §10.3), with the housemate's name. They are left
    /// out, unless nothing else is left: then they are offered with the name.
    /// </param>
    /// <returns>What to show.</returns>
    public static Keuze Kies(IEnumerable<KlusOverzicht> klussen, Sessie sessie, DateTime nu, bool vooruit, int aantal, IReadOnlyDictionary<Guid, string> bezig)
    {
        ArgumentNullException.ThrowIfNull(klussen);
        ArgumentNullException.ThrowIfNull(sessie);
        ArgumentNullException.ThrowIfNull(bezig);

        var actief = klussen.Where(k => !k.Geschrapt).ToList();
        var beschikbaar = actief
            .Where(k => !sessie.IsOvergeslagen(k.Id) && sessie.Past(k.Grootte))
            .ToList();

        var kleinGehouden = sessie.MaxGrootte != Grootte.None;

        if (vooruit)
        {
            // Getting ahead: the klus closest to due. Everything beschikbaar is a candidate, so this
            // also picks up a due klus that appeared since the screen said "niks te doen".
            var eerstvolgende = VrijEerst(beschikbaar, bezig, nu);
            return eerstvolgende.Count == 0
                ? new Keuze { Uitkomst = KeuzeUitkomst.NiksTeDoen, KleinGehouden = kleinGehouden }
                : Gekozen(eerstvolgende, nu, aantal, kleinGehouden, bezig);
        }

        var aanDeBeurt = VrijEerst([.. beschikbaar.Where(k => k.IsAanDeBeurt(nu))], bezig, nu);

        if (aanDeBeurt.Count > 0)
        {
            return Gekozen(aanDeBeurt, nu, aantal, kleinGehouden, bezig);
        }

        return new Keuze
        {
            Uitkomst = actief.Exists(k => k.IsAanDeBeurt(nu)) ? KeuzeUitkomst.AllesOvergeslagen : KeuzeUitkomst.NiksTeDoen,
            KleinGehouden = kleinGehouden,
        };
    }

    /// <summary>
    /// The candidates in order, without the ones held for a housemate; only when that leaves nothing,
    /// the held ones after all.
    /// </summary>
    private static List<KlusOverzicht> VrijEerst(List<KlusOverzicht> kandidaten, IReadOnlyDictionary<Guid, string> bezig, DateTime nu)
    {
        var vrij = Volgorde(kandidaten.Where(k => !bezig.ContainsKey(k.Id)), nu);
        return vrij.Count > 0 ? vrij : Volgorde(kandidaten, nu);
    }

    private static Keuze Gekozen(List<KlusOverzicht> volgorde, DateTime nu, int aantal, bool kleinGehouden, IReadOnlyDictionary<Guid, string> bezig)
        => new Keuze
        {
            Uitkomst = KeuzeUitkomst.Klus,
            Klus = volgorde[0],
            Vooruit = !volgorde[0].IsAanDeBeurt(nu),
            KleinGehouden = kleinGehouden,
            BezigDoor = bezig.GetValueOrDefault(volgorde[0].Id, string.Empty),
            Opties = [.. Opties(volgorde, aantal).Select(k => new Optie { Klus = k, Vooruit = !k.IsAanDeBeurt(nu), BezigDoor = bezig.GetValueOrDefault(k.Id, string.Empty) })],
        };

    /// <summary>
    /// The klussen to choose from: the most urgent of each size, then the next most urgent, up to
    /// <paramref name="aantal"/>. Smallest first, so the choice reads as "how much energy do I have".
    /// One at a time, it is simply the most urgent klus.
    /// </summary>
    private static List<KlusOverzicht> Opties(List<KlusOverzicht> volgorde, int aantal)
    {
        if (aantal <= 1)
        {
            return [volgorde[0]];
        }

        var perGrootte = volgorde.GroupBy(k => k.Grootte).Select(g => g.First()).Take(aantal).ToList();
        var aanvulling = volgorde.Where(k => !perGrootte.Contains(k)).Take(aantal - perGrootte.Count);

        return [.. perGrootte.Concat(aanvulling).OrderBy(k => k.Grootte).ThenBy(volgorde.IndexOf)];
    }

    /// <summary>
    /// Most urgent first (for klussen not due yet: the one closest to due); ties go to the smaller
    /// klus, then the one done longest ago.
    /// </summary>
    private static List<KlusOverzicht> Volgorde(IEnumerable<KlusOverzicht> klussen, DateTime nu)
        => [
            .. klussen
            .OrderByDescending(k => Urgentie(k, nu))
            .ThenBy(k => k.Grootte)
            .ThenBy(k => k.LaatstGedaan)
            .ThenBy(k => k.Naam, StringComparer.Ordinal),
        ];
}
