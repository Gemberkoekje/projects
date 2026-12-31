using System.Text.RegularExpressions;

namespace Klaverjas.core.Models;

/// <summary>
/// The club's rules as plain text, the way Dad typed them in his workbook, and how the players' page
/// reads that text (D23). The marks are his own, so he can change a rule without learning anything:
/// a number and a dot start a rule, a colon at its end makes it a heading, a dash or a letter with a
/// dot makes a point, and "name = number" makes a table row.
/// </summary>
public static partial class SpelregelsTekst
{
    private const string Punt = "•";

    /// <summary>
    /// The rules from Dad's workbook (2026-12-31), with only the typing errors corrected. The content
    /// is his, contradictions included; what he changes later is in <see cref="Instellingen.Spelregels"/>.
    /// </summary>
    public static string Standaard { get; } = Schoon("""
        1. Speelwijze:
        Bij binnenkomst wordt er eerst een nummer getrokken. U krijgt dan een puntenkaart met uw naam en het zojuist getrokken nummer erop. Op dit kaartje houdt u de stand en de pitten bij.
        Aan het einde van het derde spel dit inleveren bij de teller.
        Wij spelen volgens het Amsterdams / Utrechts klaverjassysteem.
        Per avond worden er 3 partijen van 16 spellen gedaan.
        Je speelt per avond nooit met dezelfde personen aan tafel.

        2. Geven:
        Er wordt gegeven 3-2-3 met de klok mee.

        3. Troef:
        De troef is naar eigen keuze, voor degene die links naast de schrijver zit en verplicht moet spelen.
        Elke kleur mag troef gemaakt worden, ook al heb je zelf de kleur niet.

        4. Roem:
        A. Alleen roem op tafel is geldig.
        B. Roem moet worden gemeld voor het opnemen van de slag.
        C. De roemkaarten zijn:
        4 boeren = 200 roem
        4 azen / heren / vrouwen / tienen = 100 roem
        Een vierkaart opvolgend = 50 roem
        Een driekaart opvolgend = 20 roem
        Stuk (vrouw + heer van de troef) = 20 roem

        5. De waarde van de kaarten + de laatste slag is als volgt:
        Troefboer = 20 punten
        Troefnegen (nel) = 14 punten
        Azen = 11 punten
        Tienen = 10 punten
        Heren = 4 punten
        Vrouwen = 3 punten
        Boeren = 2 punten
        De laatste slag = 10 punten

        6. Een gevraagde kleur moet altijd bekend worden.

        7. Kan niet worden bekend, is men verplicht te troeven, tenzij de slag aan de maat ligt.

        8. Kan een volgende speler eveneens niet bekennen, moet deze een hogere troef spelen dan de reeds gespeelde troef, tenzij de slag aan de maat ligt.

        9. Indien een troef wordt voorgespeeld, moet iedere volgende speler een hogere troef spelen dan de hoogste der gespeelde kaarten (overtroeven). Is dit niet mogelijk, dan moet er normaal bekend worden.

        10. Ondertroeven is alleen toegestaan als men niet anders kan.

        11. Een gespeelde kaart mag niet worden teruggenomen.

        12. Een reeds gedekte slag mag niet meer worden ingezien, met uitzondering van de eerste slag, nadat eenieder zijn/haar tweede kaart heeft gespeeld.

        13. Spelers mogen, tijdens het spel, over het spel, geen inlichtingen of adviezen verstrekken.
        Er mag natuurlijk wel over allerlei andere zaken gepraat worden.
        Ook mag je voor het begin van het spel vragen hoe er gespeeld wordt (bijvoorbeeld kleintje boer, of de manier van seinen).

        14. Onder verzaken wordt verstaan het niet nakomen van de punten in 6 tot en met 10.

        15. Puntentelling:
        a. Behaalt het paar dat het spel heeft opgenomen de meerderheid van punten (= meer dan 81 punten), dan noteren alle spelers de behaalde punten van het eigen paar.
        b. Behaalt het spelende paar niet de meerderheid van punten, dan is het paar nat en gaan alle punten naar het niet spelende paar (162 punten + alle roem).
        c. Behaalt het paar dat het spel heeft opgenomen alle slagen, dan wordt daar een pit voor genoteerd, waarvoor 100 punten roem mogen worden geschreven (162 + 100).
        d. Voor het behalen van de meerderheid is nodig: meerderheid in punten + roem.
        e. Verzaken: onder verzaken wordt verstaan het niet volgen van de spelregels volgens het Amsterdams / Utrechts spelsysteem. Men heeft pas verzaakt wanneer de slag weg is; ligt de slag nog open, dan mag men herstellen. Bij het verzaken krijgt de niet verzakende partij 162 punten en de verzakende partij 0 punten.

        16. Slotbepaling:
        - Eventuele geschillen worden direct aan de wedstrijdleiding voorgelegd.
        - Na inleveren van de telstaten kan men niets meer wijzigen.
        - Bij ongeoorloofd spel kan de desbetreffende speler verdere deelname worden ontzegd.
        - Geen kaarten trekken en weer terugsteken, ook niet de nadruk leggen op een gespeelde kaart.
        - Afnemen van geschudde kaarten moet worden toegestaan.
        - Wanneer een tot spelen verplichte speler geen plaatje heeft, mag hij/zij laten overgeven. Een tien geldt wel als een plaatje.
        - Wanneer een speler een speelavond overslaat, krijgt hij/zij daar 4200 punten voor.
        - Wanneer een speler op een speelavond een ronde moet slapen (stilzitten), krijgt hij/zij daarvoor 1600 punten per ronde.
        - In gevallen waarin dit reglement niet voorziet, beslist het bestuur.
        """);

    /// <summary>The text as it is stored: one kind of line ending, no blank ends.</summary>
    /// <param name="tekst">The text as typed.</param>
    /// <returns>The cleaned text.</returns>
    public static string Schoon(string tekst)
        => string.Join('\n', (tekst ?? string.Empty).ReplaceLineEndings("\n").Split('\n').Select(r => r.TrimEnd())).Trim();

    /// <summary>Reads the text into rules. Anything it doesn't recognise is simply a paragraph, so no text gets lost.</summary>
    /// <param name="tekst">The rules as typed.</param>
    /// <returns>The rules, in order.</returns>
    public static IReadOnlyList<Spelregel> Lees(string tekst)
    {
        var regels = new List<Spelregel>();
        var delen = new List<SpelregelDeel>();
        var huidig = new Spelregel();

        foreach (var regel in Schoon(tekst).Split('\n').Select(r => r.Trim()).Where(r => r.Length > 0))
        {
            if (NieuweRegel().Match(regel) is { Success: true } nieuw)
            {
                Afsluiten();
                var titel = nieuw.Groups["tekst"].Value;
                var isKop = titel.EndsWith(':');
                huidig = new Spelregel { Nummer = nieuw.Groups["nummer"].Value, Kop = isKop ? titel[..^1].TrimEnd() : string.Empty };
                if (!isKop)
                {
                    delen.Add(new SpelregelDeel { Tekst = titel });
                }
            }
            else
            {
                Toevoegen(delen, regel);
            }
        }

        Afsluiten();
        return regels;

        void Afsluiten()
        {
            if (huidig.Nummer.Length > 0 || delen.Count > 0)
            {
                regels.Add(huidig with { Delen = [.. delen] });
            }

            delen.Clear();
        }
    }

    private static void Toevoegen(List<SpelregelDeel> delen, string regel)
    {
        if (Letter().Match(regel) is { Success: true } letter)
        {
            delen.Add(new SpelregelDeel { Teken = letter.Groups["teken"].Value, Tekst = letter.Groups["tekst"].Value });
        }
        else if (Streepje().Match(regel) is { Success: true } streepje)
        {
            delen.Add(new SpelregelDeel { Teken = Punt, Tekst = streepje.Groups["tekst"].Value });
        }
        else if (Waarde().Match(regel) is { Success: true } waarde)
        {
            // Rows under each other are one table.
            var rij = new SpelregelWaarde { Naam = waarde.Groups["naam"].Value, Waarde = waarde.Groups["waarde"].Value };
            var vorige = delen.LastOrDefault();
            if (vorige is { Waarden.Count: > 0 })
            {
                delen[^1] = vorige with { Waarden = [.. vorige.Waarden, rij] };
            }
            else
            {
                delen.Add(new SpelregelDeel { Waarden = [rij] });
            }
        }
        else
        {
            delen.Add(new SpelregelDeel { Tekst = regel });
        }
    }

    [GeneratedRegex(@"^(?<nummer>\d{1,3})\.\s*(?<tekst>\S.*)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex NieuweRegel();

    [GeneratedRegex(@"^(?<teken>[A-Za-z]\.)\s+(?<tekst>\S.*)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Letter();

    [GeneratedRegex(@"^[-–•]\s*(?<tekst>\S.*)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Streepje();

    [GeneratedRegex(@"^(?<naam>[^=\s][^=]*?)\s*=\s*(?<waarde>\d[^=]*)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Waarde();
}
