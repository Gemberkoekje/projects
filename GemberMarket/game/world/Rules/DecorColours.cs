namespace GemberMarket.Presentation.World.Rules;

/// <summary>The decorative traffic's colours (kit/traffic.json), "#RRGGBB" in sRGB; each road user picks from them.</summary>
internal sealed record DecorColours
{
    /// <summary>Car paints.</summary>
    public required IReadOnlyList<string> Paints { get; init; }

    /// <summary>Bicycle frames.</summary>
    public required IReadOnlyList<string> Bikes { get; init; }

    /// <summary>Coats and shirts.</summary>
    public required IReadOnlyList<string> Shirts { get; init; }

    /// <summary>Trousers and skirts.</summary>
    public required IReadOnlyList<string> Trousers { get; init; }

    /// <summary>Skin.</summary>
    public required IReadOnlyList<string> Skins { get; init; }

    /// <summary>Hair.</summary>
    public required IReadOnlyList<string> Hairs { get; init; }
}
