using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>Text on the map, on a pale halo so it reads over roads and hatching.</summary>
public static class MapText
{
    private const int Halo = 5;

    /// <summary>Draws a line of text.</summary>
    /// <param name="canvas">What draws it, inside its <c>_Draw</c>.</param>
    /// <param name="font">The font.</param>
    /// <param name="size">The font size.</param>
    /// <param name="at">The left end of the baseline.</param>
    /// <param name="line">The text.</param>
    /// <param name="colour">Its colour.</param>
    public static void Draw(CanvasItem canvas, Font font, int size, Vector2 at, string line, Color colour)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.DrawStringOutline(font, at, line, HorizontalAlignment.Left, -1, size, Halo, new Color(1, 1, 1, 0.9f));
        canvas.DrawString(font, at, line, HorizontalAlignment.Left, -1, size, colour);
    }
}
