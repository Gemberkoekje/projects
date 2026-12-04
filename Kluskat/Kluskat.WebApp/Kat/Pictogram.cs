using Microsoft.AspNetCore.Html;
using System.Globalization;
using System.Text;

namespace Kluskat.WebApp.Kat;

/// <summary>The small pixel icons, drawn like the cat so everything on screen is one style.</summary>
internal static class Pictogram
{
    private static readonly Dictionary<char, string> Kleuren = new Dictionary<char, string>
    {
        ['o'] = "#3b2417",
        ['r'] = "#e8553e",
        ['R'] = "#a3262f",
        ['y'] = "#f7c948",
        ['Y'] = "#c98f22",
        ['u'] = "#7fb2f0",
        ['U'] = "#3f74c9",
        ['w'] = "#ffffff",
        ['g'] = "#46b07a",
        ['G'] = "#2b7d52",
        ['n'] = "#f08a2c",
        ['N'] = "#c4621a",
    };

    /// <summary>The streak flame.</summary>
    internal static IHtmlContent Vlam => Html(
        "vlam",
        [
            "...o...",
            "..oro..",
            "..orro.",
            ".oryro.",
            ".oryyro",
            "oryyyro",
            "oryyyro",
            ".ooooo.",
        ]);

    /// <summary>A freeze, which covers a week that did not count.</summary>
    internal static IHtmlContent Bevriezing => Html(
        "bevriezing",
        [
            "...u...",
            ".u.u.u.",
            "..uUu..",
            "uuUwUuu",
            "..uUu..",
            ".u.u.u.",
            "...u...",
        ]);

    /// <summary>An achievement medal.</summary>
    internal static IHtmlContent Medaille => Html(
        "medaille",
        [
            ".rR.Rr.",
            ".rR.Rr.",
            "..rRr..",
            "..ooo..",
            ".oyyyo.",
            "oyywyyo",
            "oyyyyYo",
            ".oyyYo.",
            "..ooo..",
        ]);

    /// <summary>A thumb up, for "one list, so less to do" on the housemate invite.</summary>
    internal static IHtmlContent Duim => Html(
        "duim",
        [
            "..oo...",
            "..oyo..",
            ".ooyooo",
            "oyyyyyo",
            "oyyyyyo",
            "oyyyyyo",
            ".ooooo.",
        ]);

    /// <summary>The "Lief" sticker: a heart.</summary>
    internal static IHtmlContent Hart => Html(
        "hart",
        [
            ".oo.oo.",
            "orrorro",
            "orwrrro",
            "orrrrro",
            ".orrro.",
            "..oro..",
            "...o...",
        ]);

    /// <summary>The "Knap!" sticker: a star.</summary>
    internal static IHtmlContent Ster => Html(
        "ster",
        [
            "...o...",
            "..oyo..",
            "ooyyyoo",
            "oyywyyo",
            ".oyyyo.",
            ".oyoyo.",
            ".oo.oo.",
        ]);

    /// <summary>The rabbit's own sticker: a carrot.</summary>
    internal static IHtmlContent Wortel => Html(
        "wortel",
        [
            "....g.g",
            "...gGg.",
            "..ooGo.",
            ".onnno.",
            ".onNo..",
            "onno...",
            "ono....",
            "oo.....",
        ]);

    /// <summary>The cat's own sticker: a fish.</summary>
    internal static IHtmlContent Vis => Html(
        "vis",
        [
            "..oooo....",
            ".ouuuuo.oo",
            "ououuuuouo",
            "ouuuuuuouo",
            ".oUUUUo.oo",
            "..oooo....",
        ]);

    private static HtmlString Html(string naam, string[] rijen)
    {
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg class=\"pictogram pictogram-{naam}\" viewBox=\"0 0 {rijen[0].Length} {rijen.Length}\" xmlns=\"http://www.w3.org/2000/svg\" shape-rendering=\"crispEdges\" aria-hidden=\"true\">");
        Pixels.Rechthoeken(svg, [.. rijen.Select(r => r.ToCharArray())], Kleuren);
        svg.Append("</svg>");
        return new HtmlString(svg.ToString());
    }
}
