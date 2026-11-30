using Microsoft.AspNetCore.Html;
using System.Globalization;
using System.Text;

namespace Kluskat.WebApp.Kat;

/// <summary>How the cat or rabbit is posed on a screen.</summary>
public enum KatHouding
{
    /// <summary>Not chosen.</summary>
    None = 0,

    /// <summary>Sitting, looking at you, blinking now and then. The klus screen.</summary>
    Zit = 1,

    /// <summary>Eyes closed in a smile, mouth open, hopping. The win screen.</summary>
    Blij = 2,

    /// <summary>Eyes shut, breathing slowly. Nothing to do, or done for now.</summary>
    Slaap = 3,
}

/// <summary>
/// The cat and the rabbit, as pixel art. Each is one 26×22 sprite drawn as a character grid (a
/// <see cref="Tekening"/>), with layers on top: the growth form, an accessory, and the pose's face.
/// Rendered as an inline SVG of merged runs with crisp edges, so it stays sharp at any size and the
/// CSS can animate parts of it (the blink and the sparkles are their own groups).
/// </summary>
/// <remarks>
/// Coordinates are (row, column) on the base sprite. Rows above it (down to <c>-Kop</c>) are
/// headroom for hats and tufts, so every animal has the same canvas and nothing jumps when it
/// dresses. Both animals use the same CSS classes (<c>kat</c>, <c>kat-zit</c>, …), so sizes and
/// animations are shared.
/// </remarks>
internal static class DierSprite
{
    /// <summary>Width of the sprite in pixels; every row has exactly this many characters.</summary>
    internal const int Breedte = 26;

    /// <summary>Rows of headroom above the base sprite.</summary>
    internal const int Kop = 6;

    /// <summary>
    /// The palette of the cat. Besides the cat: <c>r</c>/<c>R</c> red, <c>y</c>/<c>Y</c> gold,
    /// <c>u</c>/<c>U</c> blue, <c>g</c>/<c>G</c> green, <c>x</c>/<c>X</c> white, <c>l</c> glass,
    /// <c>t</c> sparkle.
    /// </summary>
    private static readonly Dictionary<char, string> KatKleuren = new Dictionary<char, string>
    {
        ['o'] = "#3b2417",
        ['a'] = "#f2a65a",
        ['b'] = "#d9823b",
        ['s'] = "#c46a2c",
        ['c'] = "#fff1dc",
        ['p'] = "#f49ca6",
        ['k'] = "#f7b6a0",
        ['e'] = "#2b1b12",
        ['w'] = "#ffffff",
        ['r'] = "#e0464e",
        ['R'] = "#a3262f",
        ['y'] = "#f7c948",
        ['Y'] = "#c98f22",
        ['u'] = "#5b8def",
        ['U'] = "#3459b8",
        ['g'] = "#46b07a",
        ['G'] = "#2b7d52",
        ['x'] = "#fffdf8",
        ['X'] = "#ddd5c8",
        ['l'] = "#d6eef8",
        ['t'] = "#ffe680",
    };

    /// <summary>The rabbit's palette: the cat's, with grey fur, a whiter blaze and a pink blush.</summary>
    private static readonly Dictionary<char, string> KonijnKleuren = new Dictionary<char, string>(KatKleuren)
    {
        ['a'] = "#a49cb4",
        ['b'] = "#857c98",
        ['s'] = "#6c6480",
        ['c'] = "#fffaf2",
        ['k'] = "#f4b3b8",
        ['x'] = "#ffffff",
        ['X'] = "#e4ddd6",
    };

    /// <summary>The cat's other coats. Dark coats get amber eyes, or the eyes would vanish into the fur.</summary>
    private static readonly Dictionary<Vacht, IReadOnlyDictionary<char, string>> KatVachten = new Dictionary<Vacht, IReadOnlyDictionary<char, string>>
    {
        [Vacht.Grijs] = Met(KatKleuren, new Dictionary<char, string> { ['a'] = "#aaa6a3", ['b'] = "#8b8783", ['s'] = "#6e6966", ['c'] = "#f4f0ea", ['k'] = "#f2b8b0" }),
        [Vacht.Zwart] = Met(KatKleuren, new Dictionary<char, string> { ['a'] = "#4b4753", ['b'] = "#3a3642", ['s'] = "#58535f", ['c'] = "#5f5a68", ['k'] = "#c98a92", ['e'] = "#e2b33c" }),
        [Vacht.Wit] = Met(KatKleuren, new Dictionary<char, string> { ['a'] = "#f6f3ef", ['b'] = "#ddd6cd", ['s'] = "#ebe5dd", ['c'] = "#ffffff" }),
        [Vacht.Lapjes] = Met(KatKleuren, new Dictionary<char, string> { ['a'] = "#463830", ['b'] = "#352a24", ['s'] = "#e08a3e", ['c'] = "#fff1dc", ['e'] = "#e2b33c" }),
    };

    /// <summary>The rabbit's other coats. The white rabbit has pink eyes, like a real one.</summary>
    private static readonly Dictionary<Vacht, IReadOnlyDictionary<char, string>> KonijnVachten = new Dictionary<Vacht, IReadOnlyDictionary<char, string>>
    {
        [Vacht.Bruin] = Met(KonijnKleuren, new Dictionary<char, string> { ['a'] = "#7c5747", ['b'] = "#5f4135", ['s'] = "#4c3329" }),
        [Vacht.Zwart] = Met(KonijnKleuren, new Dictionary<char, string> { ['a'] = "#4b4753", ['b'] = "#3a3642", ['s'] = "#34303b", ['e'] = "#e2b33c" }),
        [Vacht.Wit] = Met(KonijnKleuren, new Dictionary<char, string> { ['a'] = "#f6f3ef", ['b'] = "#ddd6cd", ['s'] = "#cfc7bd", ['c'] = "#ffffff", ['e'] = "#c2405a" }),
        [Vacht.Wildkleur] = Met(KonijnKleuren, new Dictionary<char, string> { ['a'] = "#a78b6c", ['b'] = "#876a50", ['s'] = "#6c543e", ['c'] = "#f0e4d3" }),
    };

    /// <summary>The cat.</summary>
    internal static Tekening Kat { get; } = new Tekening
    {
        Naam = "kat",

        // o outline, a fur, b fur shade, s stripe, c cream, p pink, k blush, e eye, w eye shine. The
        // tail curls up on the right in the last four columns.
        Basis =
        [
            "...o..............o.......",
            "..oao............oao......",
            "..oapo..........opao......",
            ".oappao........oappao.....",
            ".oappaooooooooooappao.....",
            ".oaaaaaasassasaaaaaao.....",
            "oaaaaaweasaasaweaaaaao....",
            "oaaaaaeeaaaaaaeeaaaaao....",
            "oaaaaaeeaaaaaaeeaaaaao....",
            "oaaakaacccppcccaakaaao....",
            "oaaaaaccocoococcaaaaao....",
            ".oaaaccccoccoccccaaao.....",
            "..oaaaccccccccccaaao...oo.",
            "...obaaccccccccaabo...osao",
            "..obaaaaccccccaaaabo..oabo",
            "..obasaaccccccaasabo..oabo",
            ".obaaaaaccccccaaaaabo.osso",
            ".obasaaaccccccaaasabo.oabo",
            ".obaaaaaaccccaaaaaabo.oabo",
            ".obaaaocccoocccoaaaboosso.",
            ".obbbbocccoocccobbbboabo..",
            "..ooooooooooooooooooooo...",
        ],
        Kleuren = KatKleuren,
        Vachten = KatVachten,

        // Two 2×3 eyes; the kitten's are 3×3, which is most of what makes it a kitten.
        Ogen = [.. Blok(6, 6, 3, 2), .. Blok(6, 14, 3, 2)],
        JongOgen = [.. Blok(6, 5, 3, 3), .. Blok(6, 14, 3, 3)],
        JongGlans = [(6, 5), (6, 14)],
        OndersteOogrij = 8,
        BlijeBoogjes = [(7, 6), (7, 7), (8, 5), (8, 8), (7, 14), (7, 15), (8, 13), (8, 16)],
        BlijeMond = new Laag(11, 10) { Rijen = ["pp", "oo"] },
        Jong = [],
        Volwassen = [],

        // The majesty: lynx tufts on the ears and a fluffy cream ruff.
        Majesteit =
        [
            new Laag(-2, 3) { Rijen = ["o", "o"] },
            new Laag(-2, 18) { Rijen = ["o", "o"] },
            new Laag(13, 5) { Rijen = ["cccccccccccc"] },
            new Laag(14, 4) { Rijen = ["cccccccccccccc"] },
            new Laag(15, 4) { Rijen = ["cc.cc.cc.cc.cc"] },
        ],
        Glans =
        [
            new Laag(-5, 0) { Rijen = [".t.", "ttt", ".t."] },
            new Laag(1, 22) { Rijen = [".t.", "ttt", ".t."] },
        ],
        KopjeKader = "0 0 22 13",
        Accessoires = new Dictionary<Accessoire, Laag[]>
        {
            [Accessoire.Feestmuts] =
            [
                new Laag(-6, 9) { Rijen = [".oo.", "orro", ".oo."] },
                new Laag(-3, 7) { Rijen = ["..oyuo..", "..ouyo..", ".oyuyuo.", ".ouyuyo.", "oyuyuyuo", "ouyuyuyo", "oooooooo"] },
            ],
            [Accessoire.Strikje] = [new Laag(13, 7) { Rijen = ["oo....oo", "orooooro", "orrRRrro", "orooooro", "oo....oo"] }],
            [Accessoire.Bril] = [new Laag(5, 4) { Rijen = [".ooo.....ooo.", "o~~~ooooo~~~o", "o~~~o...o~~~o", "o~~~o...o~~~o", ".ooo.....ooo."] }],
            [Accessoire.Bloem] = [new Laag(-1, 4) { Rijen = [".oo.oo.", "oxxoxxo", "oxxyxxo", ".oyYyo.", "oxxyxxo", "oxxoxxo", ".oo.oo."] }],
            [Accessoire.Sjaal] = [new Laag(12, 2) { Rijen = [".oooooooooooooooo.", "ogGggGggGggGggGggo", "ogGggGggGggGggGggo", ".ooooooooooogGgoo.", "...........ogGgo..", "...........ogGgo..", "...........oxxxo..", "...........ooooo.."] }],
            [Accessoire.Koksmuts] = [new Laag(-5, 6) { Rijen = ["...oooo...", ".ooxxxxoo.", "oxxxxxxxxo", "oxxXxxxXxo", "oxxxxxxxxo", ".oXxxxxXo.", ".oxxxxxxo.", ".oXXXXXXo.", ".oxxxxxxo.", ".oooooooo."] }],
            [Accessoire.Kroon] = [new Laag(-2, 7) { Rijen = ["y..yy..y", "o..oo..o", "oyoyyoyo", "oyyrryyo", "oYYYYYYo", "oooooooo"] }],
        },
    };

    /// <summary>The rabbit: a grey Dutch rabbit ("Hollander") with a white blaze and collar.</summary>
    internal static Tekening Konijn { get; } = new Tekening
    {
        Naam = "konijn",

        // The ears are a form layer (a young rabbit has short ones), so the base starts at the head.
        // The cotton tail sits on the right, in the last columns of rows 17 to 20.
        Basis =
        [
            "..........................",
            "..........................",
            "..........................",
            "..........................",
            "..........................",
            "..........................",
            "..........................",
            "....oaaaaaoooaaaaao.......",
            "...oaaaaaacccaaaaaao......",
            "..oaaaweaacccaaweaaao.....",
            "..oaaaeeaacccaaeeaaao.....",
            "..oaaaeeaacccaaeeaaao.....",
            ".oaaakkacccpcccakkaaao....",
            ".oaaaaaacccocccaaaaaao....",
            "..oaaaacccococccaaaao.....",
            "...oaacccccccccccaao......",
            "..obcccccccccccccccbo.....",
            ".obaaacccccccccccaaaboo...",
            ".obaaaacccccccccaaaaboxxo.",
            ".obaaaaacccccccaaaaaboxXo.",
            ".obbbboccccoccccobbbboo...",
            "..oooooooooooooooooooo....",
        ],
        Kleuren = KonijnKleuren,
        Vachten = KonijnVachten,
        Ogen = [.. Blok(9, 6, 3, 2), .. Blok(9, 15, 3, 2)],
        JongOgen = [.. Blok(9, 5, 3, 3), .. Blok(9, 15, 3, 3)],
        JongGlans = [(9, 5), (9, 15)],
        OndersteOogrij = 11,
        BlijeBoogjes = [(10, 6), (10, 7), (11, 5), (11, 8), (10, 15), (10, 16), (11, 14), (11, 17)],
        BlijeMond = new Laag(13, 10) { Rijen = ["ooo", "opo"] },

        // A young rabbit's ears are short; a grown one's long; the majesty adds ear tufts, a white
        // tuft between the ears and fluffy cheeks.
        Jong = [new Laag(3, 5) { Rijen = [".ooo.....ooo.", "oaaao...oaaao", "oapao...oapao", "oapao...oapao"] }],
        Volwassen = [new Laag(0, 5) { Rijen = [".ooo.....ooo.", "oaaao...oaaao", "oapao...oapao", "oapao...oapao", "oapao...oapao", "oapao...oapao", "oapao...oapao"] }],
        Majesteit =
        [
            new Laag(-2, 7) { Rijen = ["o.......o", "o.......o"] },
            new Laag(0, 5) { Rijen = [".ooo.....ooo.", "oaaao...oaaao", "oapao...oapao", "oapao...oapao", "oapao...oapao", "oapaoo.ooapao", "oapaoco.oapao"] },
            new Laag(5, 10) { Rijen = [".o.", "oco", "ccc"] },
            new Laag(9, 0) { Rijen = [".oo", "oaa", ".oa", "oa.", ".o."] },
            new Laag(9, 20) { Rijen = ["oo.", "aao", "ao.", ".ao", ".o."] },
        ],
        Glans =
        [
            new Laag(-5, 1) { Rijen = [".t.", "ttt", ".t."] },
            new Laag(2, 21) { Rijen = [".t.", "ttt", ".t."] },
        ],
        KopjeKader = "0 0 23 16",

        // The same wardrobe as the cat's: hats sit between the ears, the flower on an ear.
        Accessoires = new Dictionary<Accessoire, Laag[]>
        {
            [Accessoire.Feestmuts] =
            [
                new Laag(-3, 9) { Rijen = [".oo.", "orro", ".oo."] },
                new Laag(0, 7) { Rijen = ["..oyuo..", "..ouyo..", ".oyuyuo.", ".ouyuyo.", "oyuyuyuo", "ouyuyuyo", "oooooooo"] },
            ],
            [Accessoire.Strikje] = [new Laag(15, 8) { Rijen = ["oo...oo", "oroooro", "orrRrro", "oroooro", "oo...oo"] }],
            [Accessoire.Bril] = [new Laag(8, 4) { Rijen = [".ooo.......ooo.", "o~~~ooooooo~~~o", "o~~~o.....o~~~o", "o~~~o.....o~~~o", ".ooo.......ooo."] }],
            [Accessoire.Bloem] = [new Laag(0, 1) { Rijen = [".oo.oo.", "oxxoxxo", "oxxyxxo", ".oyYyo.", "oxxyxxo", "oxxoxxo", ".oo.oo."] }],
            [Accessoire.Sjaal] = [new Laag(15, 2) { Rijen = [".oooooooooooooooo.", "ogGggGggGggGggGggo", ".ooooooooooogGgoo.", "...........ogGgo..", "...........oxxxo..", "...........ooooo.."] }],
            [Accessoire.Koksmuts] = [new Laag(-2, 6) { Rijen = ["...oooo...", ".ooxxxxoo.", "oxxxxxxxxo", "oxxXxxxXxo", "oxxxxxxxxo", ".oXxxxxXo.", ".oxxxxxxo.", ".oXXXXXXo.", ".oxxxxxxo.", ".oooooooo."] }],
            [Accessoire.Kroon] = [new Laag(2, 7) { Rijen = ["y..yy..y", "o..oo..o", "oyoyyoyo", "oyyrryyo", "oYYYYYYo", "oooooooo"] }],
        },
    };

    /// <summary>The drawing of an animal; the cat until someone chose the rabbit.</summary>
    /// <param name="dier">The animal.</param>
    /// <returns>Its drawing.</returns>
    internal static Tekening Van(Dier dier) => dier == Dier.Konijn ? Konijn : Kat;

    /// <summary>The animal as markup that is safe to emit unencoded (it holds no input).</summary>
    /// <param name="dier">The animal.</param>
    /// <param name="houding">The pose.</param>
    /// <param name="vorm">The growth form.</param>
    /// <param name="accessoire">What it wears.</param>
    /// <param name="vacht">Its coat; another animal's coat, or none, draws its default.</param>
    /// <returns>An inline SVG.</returns>
    public static IHtmlContent Html(Dier dier, KatHouding houding, KatVorm vorm = KatVorm.Kat, Accessoire accessoire = Accessoire.None, Vacht vacht = Vacht.None)
        => new HtmlString(Svg(dier, houding, vorm, accessoire, vacht));

    /// <summary>The animal's head only, small, for a list or a button.</summary>
    /// <param name="dier">The animal.</param>
    /// <param name="vacht">Its coat.</param>
    /// <returns>An inline SVG.</returns>
    public static IHtmlContent Kopje(Dier dier, Vacht vacht = Vacht.None)
    {
        var tekening = Van(dier);
        var pixels = Schilderen(tekening, KatHouding.Zit, KatVorm.Kat, Accessoire.None);
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg class=\"kopje kopje-{tekening.Naam}\" viewBox=\"{tekening.KopjeKader}\" xmlns=\"http://www.w3.org/2000/svg\" shape-rendering=\"crispEdges\" aria-hidden=\"true\">");
        Pixels.Rechthoeken(svg, pixels, tekening.Palet(vacht), -Kop);
        svg.Append("</svg>");
        return new HtmlString(svg.ToString());
    }

    /// <summary>The animal as an SVG string.</summary>
    /// <param name="dier">The animal.</param>
    /// <param name="houding">The pose.</param>
    /// <param name="vorm">The growth form.</param>
    /// <param name="accessoire">What it wears.</param>
    /// <param name="vacht">Its coat.</param>
    /// <returns>An inline SVG.</returns>
    internal static string Svg(Dier dier, KatHouding houding, KatVorm vorm = KatVorm.Kat, Accessoire accessoire = Accessoire.None, Vacht vacht = Vacht.None)
    {
        var tekening = Van(dier);
        var palet = tekening.Palet(vacht);
        var ogen = vorm == KatVorm.Kitten ? tekening.JongOgen : tekening.Ogen;
        var pixels = Schilderen(tekening, houding, vorm, accessoire);
        var hoogte = tekening.Basis.Count;
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg class=\"kat {Klasse(houding)} {Klasse(vorm)} dier-{tekening.Naam}\" viewBox=\"0 {-Kop} {Breedte} {Kop + hoogte + 1}\" xmlns=\"http://www.w3.org/2000/svg\" shape-rendering=\"crispEdges\" aria-hidden=\"true\">");

        // A soft floor shadow under the paws, coloured by the theme.
        svg.Append(CultureInfo.InvariantCulture, $"<rect class=\"kat-schaduw\" x=\"3\" y=\"{hoogte}\" width=\"21\" height=\"1\"/>");
        svg.Append("<g class=\"kat-lijf\">");
        Pixels.Rechthoeken(svg, pixels, palet, -Kop);

        if (houding == KatHouding.Zit)
        {
            // The blink: closed-eye pixels on top, shown for a moment by a CSS animation.
            var knipper = Leeg(tekening);
            Ogen(knipper, ogen, (rij, _) => rij == tekening.OndersteOogrij ? 'o' : 'a');
            svg.Append("<g class=\"kat-knipper\">");
            Pixels.Rechthoeken(svg, knipper, palet, -Kop);
            svg.Append("</g>");
        }

        svg.Append("</g>");

        if (vorm == KatVorm.Majesteit)
        {
            var glans = Leeg(tekening);
            Array.ForEach(tekening.Glans, laag => Leggen(glans, laag));
            svg.Append("<g class=\"kat-glans\">");
            Pixels.Rechthoeken(svg, glans, palet, -Kop);
            svg.Append("</g>");
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    /// <summary>Paints the layers in order: base, form, the pose's face, then the accessory.</summary>
    private static char[][] Schilderen(Tekening tekening, KatHouding houding, KatVorm vorm, Accessoire accessoire)
    {
        var pixels = Leeg(tekening);
        Leggen(pixels, new Laag(0, 0) { Rijen = tekening.Basis });

        var vormLagen = vorm switch
        {
            KatVorm.Kitten => tekening.Jong,
            KatVorm.Majesteit => tekening.Majesteit,
            _ => tekening.Volwassen,
        };
        Array.ForEach(vormLagen, laag => Leggen(pixels, laag));

        var ogen = tekening.Ogen;
        if (vorm == KatVorm.Kitten)
        {
            Ogen(pixels, tekening.Ogen, (_, _) => 'a');
            Ogen(pixels, tekening.JongOgen, (rij, kolom) => tekening.JongGlans.Contains((rij, kolom)) ? 'w' : 'e');
            ogen = tekening.JongOgen;
        }

        if (houding == KatHouding.Blij)
        {
            Ogen(pixels, ogen, (_, _) => 'a');
            Ogen(pixels, tekening.BlijeBoogjes, (_, _) => 'o');
            Leggen(pixels, tekening.BlijeMond);
        }
        else if (houding == KatHouding.Slaap)
        {
            Ogen(pixels, ogen, (rij, _) => rij == tekening.OndersteOogrij ? 'o' : 'a');
        }

        // The accessory goes on last, so a hat sits on top of everything and glass tints whatever
        // face is underneath.
        if (tekening.Accessoires.TryGetValue(accessoire, out var lagen))
        {
            Array.ForEach(lagen, laag => Leggen(pixels, laag));
        }

        return pixels;
    }

    private static string Klasse(KatHouding houding) => houding switch
    {
        KatHouding.Blij => "kat-blij",
        KatHouding.Slaap => "kat-slaap",
        _ => "kat-zit",
    };

    private static string Klasse(KatVorm vorm) => vorm switch
    {
        KatVorm.Kitten => "kat-kitten",
        KatVorm.Majesteit => "kat-majesteit",
        _ => "kat-volwassen",
    };

    /// <summary>An empty canvas: the base sprite plus headroom, all transparent.</summary>
    private static char[][] Leeg(Tekening tekening)
        => [.. Enumerable.Range(0, Kop + tekening.Basis.Count).Select(_ => new string('.', Breedte).ToCharArray())];

    /// <summary>Paints a layer; <c>.</c> is transparent and <c>~</c> is glass over fur.</summary>
    private static void Leggen(char[][] pixels, Laag laag)
    {
        for (var r = 0; r < laag.Rijen.Count; r++)
        {
            for (var k = 0; k < laag.Rijen[r].Length; k++)
            {
                Verf(pixels, laag.Rij + r + Kop, laag.Kolom + k, laag.Rijen[r][k]);
            }
        }
    }

    private static void Verf(char[][] pixels, int y, int x, char teken)
    {
        if (teken == '.' || y < 0 || y >= pixels.Length || x < 0 || x >= Breedte)
        {
            return;
        }

        if (teken != '~')
        {
            pixels[y][x] = teken;
        }
        else if (pixels[y][x] is 'a' or 'b' or 'c' or 's' or 'k')
        {
            pixels[y][x] = 'l';
        }
    }

    private static void Ogen(char[][] pixels, IEnumerable<(int Rij, int Kolom)> cellen, Func<int, int, char> kleur)
    {
        foreach (var (rij, kolom) in cellen)
        {
            pixels[rij + Kop][kolom] = kleur(rij, kolom);
        }
    }

    /// <summary>A palette with some colours replaced.</summary>
    private static Dictionary<char, string> Met(IReadOnlyDictionary<char, string> basis, IReadOnlyDictionary<char, string> anders)
    {
        var palet = new Dictionary<char, string>(basis);
        foreach (var (teken, kleur) in anders)
        {
            palet[teken] = kleur;
        }

        return palet;
    }

    private static IEnumerable<(int Rij, int Kolom)> Blok(int rij, int kolom, int hoogte, int breedte)
        => Enumerable.Range(rij, hoogte).SelectMany(r => Enumerable.Range(kolom, breedte).Select(k => (r, k)));
}

/// <summary>One animal's drawing: the base grid, its palette, and the layers that change it.</summary>
internal sealed record Tekening
{
    /// <summary>The animal's name in the CSS classes, e.g. <c>konijn</c>.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>The sitting animal, one string of <see cref="DierSprite.Breedte"/> characters per row.</summary>
    public IReadOnlyList<string> Basis { get; init; } = [];

    /// <summary>The palette of the default coat.</summary>
    public IReadOnlyDictionary<char, string> Kleuren { get; init; } = new Dictionary<char, string>();

    /// <summary>The full palettes of the animal's other coats.</summary>
    public IReadOnlyDictionary<Vacht, IReadOnlyDictionary<char, string>> Vachten { get; init; } = new Dictionary<Vacht, IReadOnlyDictionary<char, string>>();

    /// <summary>The palette to draw a coat with.</summary>
    /// <param name="vacht">The coat.</param>
    /// <returns>The coat's palette; the default for the default coat, none, or another animal's coat.</returns>
    public IReadOnlyDictionary<char, string> Palet(Vacht vacht) => Vachten.TryGetValue(vacht, out var palet) ? palet : Kleuren;

    /// <summary>The eye pixels of the grown animal.</summary>
    public IReadOnlyList<(int Rij, int Kolom)> Ogen { get; init; } = [];

    /// <summary>The young animal's bigger eyes.</summary>
    public IReadOnlyList<(int Rij, int Kolom)> JongOgen { get; init; } = [];

    /// <summary>The shine in the young animal's eyes.</summary>
    public IReadOnlyList<(int Rij, int Kolom)> JongGlans { get; init; } = [];

    /// <summary>The bottom row of the eyes: what stays dark when they close.</summary>
    public int OndersteOogrij { get; init; }

    /// <summary>The happy face's closed eyes: two little arches.</summary>
    public IReadOnlyList<(int Rij, int Kolom)> BlijeBoogjes { get; init; } = [];

    /// <summary>The happy face's open mouth.</summary>
    public Laag BlijeMond { get; init; } = new Laag(0, 0);

    /// <summary>The layers of the young form.</summary>
    public Laag[] Jong { get; init; } = [];

    /// <summary>The layers of the grown form.</summary>
    public Laag[] Volwassen { get; init; } = [];

    /// <summary>The layers of the majesty.</summary>
    public Laag[] Majesteit { get; init; } = [];

    /// <summary>The majesty's twinkles, in their own group so they can sparkle.</summary>
    public Laag[] Glans { get; init; } = [];

    /// <summary>The SVG view box of the head alone.</summary>
    public string KopjeKader { get; init; } = string.Empty;

    /// <summary>The wardrobe. A <c>~</c> is glass: it tints fur but leaves eyes and outlines showing through.</summary>
    public IReadOnlyDictionary<Accessoire, Laag[]> Accessoires { get; init; } = new Dictionary<Accessoire, Laag[]>();
}

/// <summary>A block of pixels to paint at a position on the base sprite.</summary>
/// <param name="Rij">The row of its top-left corner (negative is headroom).</param>
/// <param name="Kolom">The column of its top-left corner.</param>
internal sealed record Laag(int Rij, int Kolom)
{
    /// <summary>Its pixels, one string per row.</summary>
    public IReadOnlyList<string> Rijen { get; init; } = [];
}
