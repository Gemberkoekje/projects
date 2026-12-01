using System.Globalization;

namespace Klaverjas.core.Standen;

/// <summary>
/// Names in the order of Dad's own member list ("Leden Samenspelers"): by surname without its
/// tussenvoegsel, so "Piet van Dijk" sorts under D, then by first name. Names are kept whole
/// ("first name [tussenvoegsel] surname"): the last word is the surname, the lower-case words
/// before it are the tussenvoegsel, and whatever comes before those is the first name.
/// </summary>
/// <remarks>The comparer holds no state and is safe to share between threads.</remarks>
public sealed class Achternaamvolgorde : IComparer<string>
{
    private static readonly StringComparer Tekst = StringComparer.Create(CultureInfo.GetCultureInfo("nl-NL"), ignoreCase: true);

    /// <summary>The one instance.</summary>
    public static Achternaamvolgorde Instance { get; } = new Achternaamvolgorde();

    private Achternaamvolgorde()
    {
    }

    /// <summary>Compares two whole names by surname, then first name, then tussenvoegsel.</summary>
    /// <param name="x">One name.</param>
    /// <param name="y">The other name.</param>
    /// <returns>Less than zero when <paramref name="x"/> comes first, zero for the same name, more than zero otherwise.</returns>
    public int Compare(string x, string y)
    {
        var a = Delen(x);
        var b = Delen(y);

        var verschil = Tekst.Compare(a.Achternaam, b.Achternaam);
        if (verschil == 0)
        {
            verschil = Tekst.Compare(a.Voornaam, b.Voornaam);
        }

        if (verschil == 0)
        {
            verschil = Tekst.Compare(a.Tussenvoegsel, b.Tussenvoegsel);
        }

        return verschil == 0 ? Tekst.Compare(x ?? string.Empty, y ?? string.Empty) : verschil;
    }

    /// <summary>Splits a whole name into first name, tussenvoegsel and surname.</summary>
    /// <param name="naam">The name as Dad typed it.</param>
    /// <returns>The parts; a one-word name is all surname.</returns>
    /// <example>
    /// <code>
    /// Achternaamvolgorde.Delen("Piet van der Berg"); // ("Piet", "van der", "Berg")
    /// Achternaamvolgorde.Delen("Jan Willem Bakker"); // ("Jan Willem", "", "Bakker")
    /// </code>
    /// </example>
    public static (string Voornaam, string Tussenvoegsel, string Achternaam) Delen(string naam)
    {
        var woorden = (naam ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (woorden.Length == 0)
        {
            return (string.Empty, string.Empty, string.Empty);
        }

        var laatste = woorden.Length - 1;
        var begin = laatste;
        while (begin > 1 && char.IsLower(woorden[begin - 1][0]))
        {
            begin--;
        }

        return (string.Join(' ', woorden[..begin]), string.Join(' ', woorden[begin..laatste]), woorden[laatste]);
    }
}
