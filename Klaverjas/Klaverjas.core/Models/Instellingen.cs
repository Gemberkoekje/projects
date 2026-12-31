using System.Text.RegularExpressions;

namespace Klaverjas.core.Models;

/// <summary>Everything Dad can change himself (D10, D17). One document.</summary>
public sealed record Instellingen
{
    /// <summary>The identity of the one settings document.</summary>
    public const string HuidigeId = "huidig";

    /// <summary>The document identity; always <see cref="HuidigeId"/>.</summary>
    public string Id { get; init; } = HuidigeId;

    /// <summary>The club's name, at the top of every screen.</summary>
    public string Club { get; init; } = "De Samenspelers";

    /// <summary>The fixed score for a member who skips an evening (R3).</summary>
    public int PuntenAfwezig { get; init; } = 4200;

    /// <summary>The weekday of the club evening.</summary>
    public DayOfWeek Speeldag { get; init; } = DayOfWeek.Monday;

    /// <summary>The first evening of the current season (R13).</summary>
    public DateOnly EersteAvond { get; init; } = new DateOnly(2026, 01, 12);

    /// <summary>Evenings without play, with the reason the standings show (R13).</summary>
    public IReadOnlyList<GeenSpeelavond> GeenSpeelavonden { get; init; } = [];

    /// <summary>The colours of the standings (R5).</summary>
    public Kleuren Kleuren { get; init; } = new Kleuren();

    /// <summary>
    /// The players' password for the standings page (D5, D7), kept readable so it can go on the slips.
    /// Empty until Dad chooses one: until then the players' page stays closed.
    /// </summary>
    public string Spelerswachtwoord { get; init; } = string.Empty;

    /// <summary>
    /// Dad's own password for /beheer as a <see cref="Wachtwoord"/> hash. Empty until he changes it;
    /// until then the password from the configuration is his.
    /// </summary>
    public string BeheerWachtwoord { get; init; } = string.Empty;

    /// <summary>
    /// Whether the players can see the member list (D22). Off until Dad turns it on, and off for
    /// everyone at once when he turns it off; the details themselves stay.
    /// </summary>
    public bool LedenlijstAan { get; init; }

    /// <summary>Dad's text above the member list, such as whom to tell when you can't come; may be empty.</summary>
    public string LedenlijstTekst { get; init; } = string.Empty;

    /// <summary>The club's rules as Dad types them (D23); <see cref="SpelregelsTekst.Lees"/> says how the page reads them.</summary>
    public string Spelregels { get; init; } = SpelregelsTekst.Standaard;

    /// <summary>The rules before the last change, for "Vorige tekst terughalen"; empty when there was none.</summary>
    public string VorigeSpelregels { get; init; } = string.Empty;

    /// <summary>Whether the players can sign in.</summary>
    public bool SpelerspaginaOpen => Spelerswachtwoord.Length > 0;

    /// <summary>The sender's name above the email (D10).</summary>
    public string AfzenderNaam { get; init; } = "Wedstrijdleiding klaverjassen";

    /// <summary>Where a player's reply goes (D2): Dad's own address. Empty until he fills it in.</summary>
    public string Antwoordadres { get; init; } = string.Empty;

    /// <summary>The email's subject; the week number follows it ("Standen week 47").</summary>
    public string Onderwerp { get; init; } = "Standen week";

    /// <summary>Whether no play is planned on a date.</summary>
    /// <param name="datum">The date.</param>
    /// <returns><see langword="true"/> for an evening without play.</returns>
    public bool IsGeenSpeelavond(DateOnly datum) => GeenSpeelavonden.Any(g => g.Datum == datum);

    /// <summary>Checks the fields Dad types.</summary>
    /// <param name="instellingen">The settings to check.</param>
    /// <returns>OK, or what is wrong, in Dutch.</returns>
    public static Result Controleer(Instellingen instellingen)
    {
        ArgumentNullException.ThrowIfNull(instellingen);

        var fouten = new List<IValidationMessage>();

        if (string.IsNullOrWhiteSpace(instellingen.Club))
        {
            fouten.Add(ValidationMessage.Error("Typ de naam van de club."));
        }

        if (instellingen.PuntenAfwezig is < 0 or > Uitslag.MaxPunten)
        {
            fouten.Add(ValidationMessage.Error("De punten bij afwezigheid moeten een gewoon getal zijn, zoals 4200."));
        }

        if (!new[] { instellingen.Kleuren.Eerste, instellingen.Kleuren.Tweede, instellingen.Kleuren.Derde, instellingen.Kleuren.Afwezig }.All(Kleuren.IsKleur))
        {
            fouten.Add(ValidationMessage.Error("Een van de kleuren klopt niet."));
        }

        if (instellingen.Antwoordadres.Length > 0 && !Emailadres.IsGeldig(instellingen.Antwoordadres))
        {
            fouten.Add(ValidationMessage.Error("Het adres voor antwoorden klopt niet. Typ een e-mailadres, zoals naam@voorbeeld.nl."));
        }

        if (string.IsNullOrWhiteSpace(instellingen.Onderwerp))
        {
            fouten.Add(ValidationMessage.Error("Typ een onderwerp voor de e-mail, zoals \"Standen week\"."));
        }

        if (instellingen.Spelerswachtwoord.Length is > 0 and < Wachtwoord.MinimumLengteSpelers)
        {
            fouten.Add(ValidationMessage.Error($"Het wachtwoord voor de spelers moet minstens {Wachtwoord.MinimumLengteSpelers} tekens hebben."));
        }

        return fouten.Count == 0 ? Result.OK : Result.WithMessages(fouten);
    }
}

/// <summary>An evening without play, such as Easter Monday (R13).</summary>
public sealed record GeenSpeelavond
{
    /// <summary>The date.</summary>
    public DateOnly Datum { get; init; }

    /// <summary>What the standings show in that week's column, such as "Pasen".</summary>
    public string Reden { get; init; } = string.Empty;
}

/// <summary>The standings' colours, as <c>#rrggbb</c> (R5). The defaults are the sheet's.</summary>
public sealed partial record Kleuren
{
    /// <summary>1st place.</summary>
    public string Eerste { get; init; } = "#ffff00";

    /// <summary>2nd place.</summary>
    public string Tweede { get; init; } = "#e9a3e4";

    /// <summary>3rd place.</summary>
    public string Derde { get; init; } = "#5bb8ec";

    /// <summary>Absent.</summary>
    public string Afwezig { get; init; } = "#92d88b";

    /// <summary>Whether a value is a colour the page can use safely.</summary>
    /// <param name="waarde">The value.</param>
    /// <returns><see langword="true"/> for <c>#rrggbb</c>.</returns>
    public static bool IsKleur(string waarde) => waarde is not null && KleurPatroon().IsMatch(waarde);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex KleurPatroon();
}
