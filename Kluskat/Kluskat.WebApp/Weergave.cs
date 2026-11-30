using Microsoft.AspNetCore.Html;

namespace Kluskat.WebApp;

/// <summary>Dutch display text shared by the pages.</summary>
internal static class Weergave
{
    private static readonly string[] Aanmoedigingen =
    [
        "Eentje maar.",
        "Deze kan je!",
        "Ik kijk mee.",
        "Even doen, dan is het klaar.",
        "Klein stapje.",
        "Samen lukt dit.",
        "Ik geloof in je.",
    ];

    private static readonly string[] Juichkreten =
    [
        "Lekker bezig!",
        "Prrrrrr!",
        "Kijk jou nou!",
        "Goed gedaan!",
        "Wat een held!",
        "De kat is trots.",
        "Yes!",
    ];

    private static readonly string[] KonijnJuichkreten =
    [
        "Lekker bezig!",
        "Hop hop!",
        "Kijk jou nou!",
        "Goed gedaan!",
        "Wat een held!",
        "Het konijn is trots.",
        "Yes!",
    ];

    private static readonly string[] Dagen = ["zondag", "maandag", "dinsdag", "woensdag", "donderdag", "vrijdag", "zaterdag"];

    private static readonly string[] Maanden = ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];

    /// <summary>What the cat says above a klus.</summary>
    /// <returns>A random encouragement.</returns>
    internal static string Aanmoediging() => Aanmoedigingen[Random.Shared.Next(Aanmoedigingen.Length)];

    /// <summary>What the cat or rabbit says after a "Gedaan".</summary>
    /// <param name="dier">The animal.</param>
    /// <returns>A random cheer.</returns>
    internal static string Juich(Dier dier)
    {
        var kreten = dier == Dier.Konijn ? KonijnJuichkreten : Juichkreten;
        return kreten[Random.Shared.Next(kreten.Length)];
    }

    /// <summary>The animal with its article, to start a sentence with.</summary>
    /// <param name="dier">The animal.</param>
    /// <returns>"Het konijn" or "De kat".</returns>
    internal static string HetDier(Dier dier) => dier == Dier.Konijn ? "Het konijn" : "De kat";

    /// <summary>How the maatjes card describes someone's animal.</summary>
    /// <param name="dier">The animal.</param>
    /// <returns>E.g. "met een konijn".</returns>
    internal static string MetEen(Dier dier) => dier switch
    {
        Dier.Konijn => "met een konijn",
        Dier.Kat => "met een kat",
        _ => "kiest nog een dier",
    };

    /// <summary>A coat's name on the "Je dier" card.</summary>
    /// <param name="vacht">The coat.</param>
    /// <returns>E.g. "Lapjes".</returns>
    internal static string VachtNaam(Vacht vacht) => vacht switch
    {
        Vacht.Rood => "Rood",
        Vacht.Grijs => "Grijs",
        Vacht.Zwart => "Zwart",
        Vacht.Wit => "Wit",
        Vacht.Lapjes => "Lapjes",
        Vacht.Bruin => "Bruin",
        Vacht.Wildkleur => "Wild",
        _ => string.Empty,
    };

    /// <summary>The stickers, in the order the maatje page shows them.</summary>
    internal static IReadOnlyList<Sticker> Stickers { get; } = [Sticker.Lief, Sticker.Knap, Sticker.LekkerBezig, Sticker.Dier];

    /// <summary>A sticker's word.</summary>
    /// <param name="sticker">The sticker.</param>
    /// <param name="van">The cheerer's animal, which decides the fourth sticker.</param>
    /// <returns>E.g. "Knap!".</returns>
    internal static string StickerNaam(Sticker sticker, Dier van) => sticker switch
    {
        Sticker.Lief => "Lief",
        Sticker.Knap => "Knap!",
        Sticker.LekkerBezig => "Lekker bezig",
        Sticker.Dier => van == Dier.Konijn ? "Hop hop!" : "Prrr!",
        _ => string.Empty,
    };

    /// <summary>A sticker's picture.</summary>
    /// <param name="sticker">The sticker.</param>
    /// <param name="van">The cheerer's animal: a carrot from the rabbit, a fish from the cat.</param>
    /// <returns>A small pixel icon.</returns>
    internal static IHtmlContent StickerPlaatje(Sticker sticker, Dier van) => sticker switch
    {
        Sticker.Lief => Pictogram.Hart,
        Sticker.Knap => Pictogram.Ster,
        Sticker.LekkerBezig => Pictogram.Vlam,
        Sticker.Dier => van == Dier.Konijn ? Pictogram.Wortel : Pictogram.Vis,
        _ => HtmlString.Empty,
    };

    /// <summary>The day heading on the maatje page.</summary>
    /// <param name="utc">When the klus was done.</param>
    /// <param name="nu">The current moment (UTC).</param>
    /// <returns>"Vandaag", "Gisteren" or e.g. "zaterdag 28 november".</returns>
    internal static string Dag(DateTime utc, DateTime nu)
    {
        var dag = Kalender.Datum(utc);
        var vandaag = Kalender.Datum(nu);

        if (dag == vandaag)
        {
            return "Vandaag";
        }

        return dag == vandaag.AddDays(-1) ? "Gisteren" : DatumLang(utc);
    }

    /// <summary>A UTC instant as a local time of day.</summary>
    /// <param name="utc">The instant.</param>
    /// <returns>E.g. "14:32".</returns>
    internal static string Tijd(DateTime utc) => Kalender.Lokaal(utc).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A UTC instant as a local date in words.</summary>
    /// <param name="utc">The instant.</param>
    /// <returns>E.g. "maandag 7 december". Written out by hand, so it doesn't depend on the culture data in the image.</returns>
    internal static string DatumLang(DateTime utc)
    {
        var datum = Kalender.Datum(utc);
        return $"{Dagen[(int)datum.DayOfWeek]} {datum.Day} {Maanden[datum.Month - 1]}";
    }

    /// <summary>The size chip text.</summary>
    /// <param name="grootte">The size.</param>
    /// <returns>Roughly how long, in words.</returns>
    internal static string Grootte(Grootte grootte) => grootte switch
    {
        core.Enums.Grootte.Klein => "± 5 min",
        core.Enums.Grootte.Middel => "± 15 min",
        core.Enums.Grootte.Groot => "30+ min",
        _ => string.Empty,
    };

    /// <summary>The CSS modifier of the size chip.</summary>
    /// <param name="grootte">The size.</param>
    /// <returns>A class name.</returns>
    internal static string GrootteKlasse(Grootte grootte) => grootte switch
    {
        core.Enums.Grootte.Klein => "chip-klein",
        core.Enums.Grootte.Middel => "chip-middel",
        core.Enums.Grootte.Groot => "chip-groot",
        _ => string.Empty,
    };

    /// <summary>The size in a word, for the beheer list.</summary>
    /// <param name="grootte">The size.</param>
    /// <returns>Klein, middel or groot.</returns>
    internal static string GrootteWoord(Grootte grootte) => grootte switch
    {
        core.Enums.Grootte.Klein => "klein",
        core.Enums.Grootte.Middel => "middel",
        core.Enums.Grootte.Groot => "groot",
        _ => "?",
    };

    /// <summary>"1 klusje" or "6 klusjes".</summary>
    /// <param name="aantal">How many.</param>
    /// <returns>The count with the right noun.</returns>
    internal static string Klusjes(int aantal) => aantal == 1 ? "1 klusje" : $"{aantal} klusjes";

    /// <summary>The Dutch name of an accessory.</summary>
    /// <param name="accessoire">The accessory.</param>
    /// <returns>E.g. "feestmuts".</returns>
    internal static string AccessoireNaam(Accessoire accessoire) => accessoire switch
    {
        Accessoire.Feestmuts => "feestmuts",
        Accessoire.Strikje => "strikje",
        Accessoire.Bril => "bril",
        Accessoire.Bloem => "bloemetje",
        Accessoire.Sjaal => "sjaal",
        Accessoire.Koksmuts => "koksmuts",
        Accessoire.Kroon => "kroon",
        _ => "niets",
    };

    /// <summary>A 0–1 fraction as a CSS percentage.</summary>
    /// <param name="fractie">The fraction.</param>
    /// <returns>E.g. "42.5%".</returns>
    internal static string Procent(double fractie)
        => (Math.Clamp(fractie, 0, 1) * 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%";

    /// <summary>"1 week" or "4 weken".</summary>
    /// <param name="aantal">How many.</param>
    /// <returns>The count with the right noun.</returns>
    internal static string Weken(int aantal) => aantal == 1 ? "1 week" : $"{aantal} weken";

    /// <summary>A UTC instant as a local date, for the beheer pages.</summary>
    /// <param name="utc">The instant.</param>
    /// <returns>E.g. "28-10-2026".</returns>
    internal static string Datum(DateTime utc)
        => Kalender.Datum(utc).ToString("d-M-yyyy", System.Globalization.CultureInfo.InvariantCulture);
}
