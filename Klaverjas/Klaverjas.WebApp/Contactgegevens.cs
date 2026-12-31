using System.Text.RegularExpressions;

namespace Klaverjas.WebApp;

/// <summary>
/// Phone numbers, email addresses and postal addresses as Dad types them, made ready to tap on a
/// phone or to read in two lines (D22).
/// </summary>
public static partial class Contactgegevens
{
    /// <summary>The number for a <c>tel:</c> link, so a player can be called from a phone.</summary>
    /// <param name="telefoon">The phone number as Dad typed it, such as <c>06-12345678</c>.</param>
    /// <returns>Its digits, with a leading <c>+</c> kept; empty when there is nothing to call.</returns>
    public static string BelLink(string telefoon)
    {
        var tekst = (telefoon ?? string.Empty).Trim();
        var cijfers = new string([.. tekst.Where(char.IsAsciiDigit)]);
        if (cijfers.Length == 0 || !tekst.All(c => char.IsAsciiDigit(c) || c is ' ' or '-' or '(' or ')' or '.' or '+'))
        {
            return string.Empty;
        }

        return tekst.StartsWith('+') ? "+" + cijfers : cijfers;
    }

    /// <summary>A postal address in lines: the street, then the postcode and town.</summary>
    /// <param name="adres">The address in one line, "Dorpsstraat 1, 1234 AB Ons Dorp".</param>
    /// <returns>Two lines when there is a postcode or a comma to split at, otherwise the one line; none for an empty address.</returns>
    public static IReadOnlyList<string> Adresregels(string adres)
    {
        var tekst = (adres ?? string.Empty).Trim();
        var postcode = VoorPostcode().Match(tekst);
        var (einde, begin) = postcode.Success
            ? (postcode.Index, postcode.Index + postcode.Length)
            : (tekst.LastIndexOf(','), tekst.LastIndexOf(',') + 1);

        return einde > 0
            ? [tekst[..einde].TrimEnd(), tekst[begin..].TrimStart()]
            : [.. new[] { tekst }.Where(r => r.Length > 0)];
    }

    /// <summary>
    /// Cuts Dad's text above the member list into pieces, so the page can make the numbers and the
    /// email addresses in it something to tap. A question at the start ("Kunt u niet komen?") is the heading.
    /// </summary>
    /// <param name="tekst">The text as Dad typed it.</param>
    /// <returns>The pieces; together they are the whole text.</returns>
    public static IReadOnlyList<Tekststuk> Stukken(string tekst)
    {
        var rest = tekst ?? string.Empty;
        var stukken = new List<Tekststuk>();
        var vraag = Beginvraag().Match(rest);
        if (vraag.Success)
        {
            stukken.Add(new Tekststuk { Tekst = vraag.Value, IsKop = true });
            rest = rest[vraag.Length..];
        }

        var tot = 0;
        foreach (Match m in NummerOfMail().Matches(rest))
        {
            Gewoon(rest[tot..m.Index]);
            stukken.Add(new Tekststuk { Tekst = m.Value, Link = m.Value.Contains('@', StringComparison.Ordinal) ? $"mailto:{m.Value}" : $"tel:{BelLink(m.Value)}" });
            tot = m.Index + m.Length;
        }

        Gewoon(rest[tot..]);
        return stukken;

        void Gewoon(string stuk)
        {
            if (stuk.Length > 0)
            {
                stukken.Add(new Tekststuk { Tekst = stuk });
            }
        }
    }

    [GeneratedRegex(@"[\s,]+(?=\d{4}\s?[A-Za-z]{2}\b)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex VoorPostcode();

    [GeneratedRegex(@"^[^.!?\n]+\?", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Beginvraag();

    // A Dutch number: 0 (or +31) and 9 more digits, with spaces or dashes in between.
    [GeneratedRegex(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)+|(?<![\d+])(?:\+31|0031|0)(?:[ -]{0,3}\d){9}(?!\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex NummerOfMail();
}

/// <summary>A piece of Dad's text: plain, the heading, or something to tap.</summary>
public sealed record Tekststuk
{
    /// <summary>The text itself.</summary>
    public string Tekst { get; init; } = string.Empty;

    /// <summary>Where a tap goes (<c>tel:</c> or <c>mailto:</c>); empty for plain text.</summary>
    public string Link { get; init; } = string.Empty;

    /// <summary>Whether this is the question the text opens with.</summary>
    public bool IsKop { get; init; }
}
