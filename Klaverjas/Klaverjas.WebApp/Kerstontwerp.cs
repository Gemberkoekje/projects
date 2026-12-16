using System.Globalization;

namespace Klaverjas.WebApp;

/// <summary>
/// How each Christmas card is dressed (D20, <c>mock/kerstkaarten.html</c>): one light green for every
/// card, the same texts, and still every card its own. The front has a rosette with the place, a
/// double frame in the card's own colour, the four suits turned to other corners, and one of five
/// drawings at the bottom; the back one of six arrangements of holly, tree, baubles, snowflakes,
/// candles and stars. Positions are in mm on a panel of 99 × 142.5 mm. The drawings in
/// <c>wwwroot/img/kerst</c> are our own, no clip art.
/// </summary>
public static class Kerstontwerp
{
    /// <summary>Every card's background, front and back (your call, 2026-12-15).</summary>
    public const string Lichtgroen = "#e2f3da";

    /// <summary>The front's text colours: dark enough to read on the green, a different pair per card.</summary>
    public static IReadOnlyList<Tekstkleur> Tekstkleuren { get; } =
    [
        Tekst("#5b2fa3", "#5b2fa3"),
        Tekst("#1f3f78", "#c8102e"),
        Tekst("#8b1e1e", "#1f3f78"),
        Tekst("#2b3fc4", "#c8102e"),
        Tekst("#7a1f6a", "#1f3f78"),
        Tekst("#6b2c0c", "#5b2fa3"),
        Tekst("#0f5d55", "#8b1e1e"),
        Tekst("#234e8a", "#7a1f6a"),
    ];

    /// <summary>The frame and the rosette: gold, silver and bronze for the top 3, then five more.</summary>
    public static IReadOnlyList<Accent> Accenten { get; } =
    [
        Kleur("#c99a17", "#f7dc6f"),
        Kleur("#8c96a1", "#e4e8ec"),
        Kleur("#a8652c", "#eab98c"),
        Kleur("#c8102e", "#f6a3b0"),
        Kleur("#2b5fb8", "#a9c6f2"),
        Kleur("#7a3fb0", "#d6b6f2"),
        Kleur("#13877a", "#9fe0d6"),
        Kleur("#d0671a", "#f6c393"),
    ];

    /// <summary>The four suits, in the order they go round the front's corners.</summary>
    public static IReadOnlyList<string> Kleuren { get; } = ["♠", "♥", "♣", "♦"];

    /// <summary>The front's corners for the suits, as on Dad's own card.</summary>
    public static IReadOnlyList<string> Hoeken { get; } = ["top:30mm;left:5mm", "top:30mm;right:5mm", "bottom:9mm;right:5mm", "bottom:30mm;left:5mm"];

    /// <summary>The front's bottom drawing, one of five.</summary>
    public static IReadOnlyList<Tekening> Onderkanten { get; } =
    [
        Plaatje("hulst", string.Empty, 36),
        Plaatje("sterren", string.Empty, 40),
        Plaatje("waaier", string.Empty, 32),
        Plaatje("lauwer", string.Empty, 44),
        Plaatje("bellen", string.Empty, 32),
    ];

    /// <summary>
    /// Six ways to dress the back. The suits move with the drawings so nothing overlaps; the text at
    /// the bottom runs down the middle, so the lowest suit always sits in a bottom corner.
    /// </summary>
    public static IReadOnlyList<Achterkant> Achterkanten { get; } =
    [
        Achter(
            [Plaatje("hulst", "top:24mm;left:1mm", 32), Plaatje("boom", "bottom:20mm;right:5mm", 24)],
            [Teken("♠", "top:28mm;left:33mm"), Teken("♥", "top:31mm;right:6mm"), Teken("♦", "bottom:36mm;left:6mm"), Teken("♣", "bottom:6mm;right:6mm")]),
        Achter(
            [Plaatje("hulst", "top:24mm;right:1mm", 32, gespiegeld: true), Plaatje("boom", "bottom:20mm;left:5mm", 24)],
            [Teken("♠", "top:31mm;left:6mm"), Teken("♥", "top:28mm;right:33mm"), Teken("♦", "bottom:36mm;right:6mm"), Teken("♣", "bottom:6mm;left:6mm")]),
        Achter(
            [
                Plaatje("bal-rood", "top:-2mm;left:4mm", 9), Plaatje("bal-blauw", "top:-2mm;right:4mm", 9),
                Plaatje("ster", "top:84mm;left:22mm", 7), Plaatje("ster", "top:95mm;left:36mm", 5),
                Plaatje("boom", "bottom:20mm;right:5mm", 22),
            ],
            [Teken("♠", "top:30mm;left:6mm"), Teken("♥", "top:30mm;right:6mm"), Teken("♦", "bottom:36mm;left:6mm"), Teken("♣", "bottom:6mm;left:6mm")]),
        Achter(
            [
                Plaatje("vlok", "top:27mm;left:5mm", 9), Plaatje("vlok", "top:37mm;right:9mm", 7),
                Plaatje("vlok", "top:92mm;right:16mm", 6), Plaatje("vlok", "top:22mm;right:3mm", 6),
                Plaatje("vlok", "top:84mm;left:34mm", 5), Plaatje("boom", "bottom:20mm;left:5mm", 24),
            ],
            [Teken("♠", "top:29mm;left:18mm"), Teken("♥", "top:28mm;right:18mm"), Teken("♦", "bottom:36mm;right:6mm"), Teken("♣", "bottom:6mm;right:6mm")]),
        Achter(
            [
                Plaatje("hulst", "top:24mm;left:1mm", 32), Plaatje("kaars", "bottom:20mm;left:6mm", 13),
                Plaatje("kaars", "bottom:20mm;left:18mm", 10), Plaatje("ster", "top:84mm;right:12mm", 8),
                Plaatje("ster", "top:94mm;right:24mm", 5),
            ],
            [Teken("♠", "top:28mm;left:33mm"), Teken("♥", "top:31mm;right:6mm"), Teken("♦", "bottom:36mm;right:6mm"), Teken("♣", "bottom:6mm;right:6mm")]),
        Achter(
            [
                Plaatje("hulst", "top:24mm;right:1mm", 32, gespiegeld: true), Plaatje("ster", "top:30mm;left:6mm", 8),
                Plaatje("ster", "top:86mm;left:18mm", 6), Plaatje("ster", "top:96mm;right:30mm", 5),
                Plaatje("bal-goud", "bottom:18mm;right:6mm", 10), Plaatje("bal-rood", "bottom:22mm;right:17mm", 8),
            ],
            [Teken("♠", "top:40mm;left:6mm"), Teken("♥", "top:28mm;right:33mm"), Teken("♦", "bottom:36mm;left:6mm"), Teken("♣", "bottom:6mm;left:6mm")]),
    ];

    /// <summary>The rosette's scalloped edge: 18 petals round its middle.</summary>
    public static IReadOnlyList<Blaadje> RozetBlaadjes { get; } =
    [
        .. Enumerable.Range(0, 18).Select(k =>
        {
            var hoek = k * Math.PI / 9;
            return new Blaadje { X = Getal(22 * Math.Cos(hoek)), Y = Getal(22 * Math.Sin(hoek)) };
        }),
    ];

    /// <summary>
    /// The design of the card at a position in the list. Every part turns per card: the back (6), the
    /// front's bottom (5), its corners (4) and text colours (8), so no two of the first 24 cards are the
    /// same and neighbours never share a back or a bottom.
    /// </summary>
    /// <param name="index">The card's position, from 0.</param>
    /// <returns>Which colours and drawings the card gets.</returns>
    public static Ontwerp Voor(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);

        return new Ontwerp
        {
            Tekstkleur = index % Tekstkleuren.Count,
            Accent = index < 3 ? index : 3 + ((index - 3) % (Accenten.Count - 3)),
            Achterkant = index % Achterkanten.Count,
            Onderkant = index % Onderkanten.Count,
            Draai = index % Hoeken.Count,
        };
    }

    /// <summary>Whether a suit is printed red.</summary>
    /// <param name="kleur">The suit.</param>
    /// <returns><see langword="true"/> for hearts and diamonds.</returns>
    public static bool IsRood(string kleur) => kleur is "♥" or "♦";

    private static string Getal(double waarde) => waarde.ToString("0.##", CultureInfo.InvariantCulture);

    private static Tekstkleur Tekst(string naam, string plaats) => new Tekstkleur { Naam = naam, Plaats = plaats };

    private static Accent Kleur(string kleur, string licht) => new Accent { Kleur = kleur, Licht = licht };

    private static Tekening Plaatje(string naam, string plek, int breedte, bool gespiegeld = false)
        => new Tekening { Naam = naam, Plek = plek, Breedte = breedte, Gespiegeld = gespiegeld };

    private static Teken Teken(string kleur, string plek) => new Teken { Kleur = kleur, Plek = plek };

    private static Achterkant Achter(IReadOnlyList<Tekening> tekeningen, IReadOnlyList<Teken> kleuren)
        => new Achterkant { Tekeningen = tekeningen, Kleuren = kleuren };
}

/// <summary>Which of <see cref="Kerstontwerp"/>'s colours and drawings one card gets, by position in each list.</summary>
public sealed record Ontwerp
{
    /// <summary>The front's text colours.</summary>
    public int Tekstkleur { get; init; }

    /// <summary>The frame and the rosette.</summary>
    public int Accent { get; init; }

    /// <summary>The back's arrangement.</summary>
    public int Achterkant { get; init; }

    /// <summary>The front's bottom drawing.</summary>
    public int Onderkant { get; init; }

    /// <summary>How far the front's suits are turned round the corners.</summary>
    public int Draai { get; init; }
}

/// <summary>The front's text colours.</summary>
public sealed record Tekstkleur
{
    /// <summary>The name's colour.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>The colour of the place and the lines under it.</summary>
    public string Plaats { get; init; } = string.Empty;
}

/// <summary>A card's own colour, for the frame and the rosette.</summary>
public sealed record Accent
{
    /// <summary>The full colour.</summary>
    public string Kleur { get; init; } = string.Empty;

    /// <summary>A lighter one, for the rosette's petals.</summary>
    public string Licht { get; init; } = string.Empty;
}

/// <summary>A drawing placed on a panel.</summary>
public sealed record Tekening
{
    /// <summary>The file in <c>wwwroot/img/kerst</c>, without <c>.svg</c>.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>Where, as CSS (in mm); empty where the stylesheet places it.</summary>
    public string Plek { get; init; } = string.Empty;

    /// <summary>The width in mm.</summary>
    public int Breedte { get; init; }

    /// <summary>Whether it is drawn mirrored.</summary>
    public bool Gespiegeld { get; init; }
}

/// <summary>A suit placed on a panel.</summary>
public sealed record Teken
{
    /// <summary>The suit.</summary>
    public string Kleur { get; init; } = string.Empty;

    /// <summary>Where, as CSS (in mm).</summary>
    public string Plek { get; init; } = string.Empty;
}

/// <summary>One arrangement of the back.</summary>
public sealed record Achterkant
{
    /// <summary>The drawings.</summary>
    public IReadOnlyList<Tekening> Tekeningen { get; init; } = [];

    /// <summary>The four suits.</summary>
    public IReadOnlyList<Teken> Kleuren { get; init; } = [];
}

/// <summary>One petal of the rosette's edge, as SVG coordinates.</summary>
public sealed record Blaadje
{
    /// <summary>The x.</summary>
    public string X { get; init; } = string.Empty;

    /// <summary>The y.</summary>
    public string Y { get; init; } = string.Empty;
}
