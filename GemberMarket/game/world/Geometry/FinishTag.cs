using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// Carries a surface's <see cref="Finish"/>, and whether it is an edge a modeller would dry-brush lighter, in its
/// vertex colour's alpha, which the opaque scenery shader reads (materials/scenery.gdshader): alpha is
/// 1 − (2 × finish + edge) / 255, so an untagged colour (alpha 1) is plain paint and no edge.
/// </summary>
internal static class FinishTag
{
    /// <summary>The colour with the given finish, keeping whether it is an edge.</summary>
    public static Color With(Color colour, Finish finish) =>
        new(colour.R, colour.G, colour.B, 1 - (((2 * (int)finish) + (IsEdge(colour) ? 1 : 0)) / 255f));

    /// <summary>The colour marked as a raised edge, keeping its finish.</summary>
    public static Color AsEdge(Color colour) =>
        new(colour.R, colour.G, colour.B, 1 - (((2 * (int)Of(colour)) + 1) / 255f));

    /// <summary>The finish a colour carries.</summary>
    public static Finish Of(Color colour) => (Finish)(Code(colour) / 2);

    /// <summary>Whether a colour is marked as a raised edge.</summary>
    public static bool IsEdge(Color colour) => Code(colour) % 2 == 1;

    private static int Code(Color colour) => (int)Math.Round((1 - colour.A) * 255);
}
