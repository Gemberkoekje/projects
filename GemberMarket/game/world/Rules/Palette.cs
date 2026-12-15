using Godot;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>Colours in the kit's JSON are "#RRGGBB" strings in sRGB, as in the design canvas.</summary>
internal static class Palette
{
    /// <summary>Whether a string is a colour the kit accepts.</summary>
    public static bool IsValid(string text) => text.Length is 7 or 9 && text[0] == '#' && Color.HtmlIsValid(text);

    /// <summary>The colour of a "#RRGGBB" string.</summary>
    public static Color Parse(string text) => Color.FromHtml(text);

    /// <summary>A colour made lighter (factor above 1) or darker (below 1), keeping its hue.</summary>
    public static Color Shade(Color colour, float factor) =>
        new(Math.Clamp(colour.R * factor, 0, 1), Math.Clamp(colour.G * factor, 0, 1), Math.Clamp(colour.B * factor, 0, 1), colour.A);
}
