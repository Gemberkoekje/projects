using System.Globalization;
using Zeef.core.Sieves;

namespace Zeef.WebApp;

/// <summary>How the pages say things: the Dutch words for states, badges and tiers, sizes and ages.</summary>
public static class Weergave
{
    /// <summary>Dutch number formatting: 2.410 seeders.</summary>
    public static readonly CultureInfo Nederlands = CultureInfo.GetCultureInfo("nl-NL");

    /// <summary>The CSS class and word of a badge.</summary>
    /// <param name="badge">The badge.</param>
    /// <returns>Class and label.</returns>
    public static (string Klasse, string Woord) Badge(Badge badge) => badge switch
    {
        Zeef.core.Enums.Badge.Green => ("goed", "Goed"),
        Zeef.core.Enums.Badge.Orange => ("twijfel", "Twijfel"),
        _ => ("neutraal", "Zwak"),
    };

    /// <summary>A size, e.g. "412 MB".</summary>
    /// <param name="bytes">The size.</param>
    /// <returns>The text.</returns>
    public static string Grootte(long bytes) => ByteSize.Format(bytes);

    /// <summary>A count, with a Dutch thousands separator.</summary>
    /// <param name="aantal">The number.</param>
    /// <returns>The text.</returns>
    public static string Getal(int aantal) => aantal.ToString("N0", Nederlands);

    /// <summary>How old a release is: "5 uur", "3 dagen", "2 weken", "1 maand".</summary>
    /// <param name="moment">When it was published.</param>
    /// <param name="nu">Now.</param>
    /// <returns>The text.</returns>
    public static string Leeftijd(DateTime moment, DateTime nu)
    {
        var leeftijd = nu - moment;
        return leeftijd switch
        {
            { TotalHours: < 1 } => "net nieuw",
            { TotalDays: < 1 } => Meervoud((int)leeftijd.TotalHours, "uur", "uur"),
            { TotalDays: < 14 } => Meervoud((int)leeftijd.TotalDays, "dag", "dagen"),
            { TotalDays: < 30 } => Meervoud((int)(leeftijd.TotalDays / 7), "week", "weken"),
            { TotalDays: < 730 } => Meervoud((int)(leeftijd.TotalDays / 30), "maand", "maanden"),
            _ => Meervoud((int)(leeftijd.TotalDays / 365), "jaar", "jaar"),
        };
    }

    /// <summary>"1 dag", "3 dagen".</summary>
    /// <param name="aantal">How many.</param>
    /// <param name="een">The singular.</param>
    /// <param name="meer">The plural.</param>
    /// <returns>The text.</returns>
    public static string Meervoud(int aantal, string een, string meer) => $"{aantal} {(aantal == 1 ? een : meer)}";

    /// <summary>Software or games.</summary>
    /// <param name="categorie">The category.</param>
    /// <returns>The word.</returns>
    public static string Categorie(Category categorie) => categorie == Category.Games ? "Games" : "Software";

    /// <summary>The Dutch name of a tier, as on the Regels page.</summary>
    /// <param name="tier">The tier.</param>
    /// <returns>The word.</returns>
    public static string Tier(IndexerTier tier) => tier switch
    {
        IndexerTier.Private => "Privé",
        IndexerTier.Curated => "Gecontroleerd",
        IndexerTier.Blocked => "Geblokkeerd",
        _ => "Open",
    };

    /// <summary>The step a running download is at.</summary>
    /// <param name="toestand">Its state.</param>
    /// <returns>The words on its badge.</returns>
    public static string Stap(DownloadState toestand) => toestand switch
    {
        DownloadState.Chosen => "Naar qBittorrent",
        DownloadState.FetchingMetadata => "Bestandslijst ophalen",
        DownloadState.Inspected => "Bestandslijst goedgekeurd",
        DownloadState.Downloading => "Downloaden",
        DownloadState.Scanning => "Virusscan",
        DownloadState.Seeding => "In je bibliotheek",
        DownloadState.Quarantined => "In quarantaine",
        DownloadState.Done => "In je bibliotheek",
        DownloadState.Rejected => "Afgekeurd",
        DownloadState.Cancelled => "Geannuleerd",
        DownloadState.Purged => "Gewist",
        _ => "Onbekend",
    };

    /// <summary>Where a promoted release is, relative to the share: "Software/Krita 5.3.1".</summary>
    /// <param name="download">The download.</param>
    /// <returns>The folder.</returns>
    public static string Bibliotheek(DownloadOverview download)
    {
        ArgumentNullException.ThrowIfNull(download);

        return LibraryLayout.ReleaseFolder(download.Category, download.Title);
    }

    /// <summary>The messages of a result, for the page.</summary>
    /// <param name="result">A failed result.</param>
    /// <returns>Its messages.</returns>
    public static string[] Berichten(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return [.. result.Messages.Select(m => m.Message ?? string.Empty)];
    }

    /// <summary>A whole percentage, for a progress bar.</summary>
    /// <param name="fractie">Between 0 and 1.</param>
    /// <returns>0 to 100.</returns>
    public static int Procent(double fractie) => (int)Math.Clamp(Math.Floor(fractie * 100), 0, 100);
}
