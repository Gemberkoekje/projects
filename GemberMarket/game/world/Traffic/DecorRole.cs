namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// What colour a vertex of a decorative mesh takes (materials/decor.gdshader): its own fixed colour, or one of the
/// instance's colours, or a light. Stored in the vertex's UV.x, so the numbers are fixed.
/// </summary>
internal enum DecorRole
{
    /// <summary>The vertex's own colour: tyres, trim, shoes.</summary>
    None = 0,

    /// <summary>The car's paint.</summary>
    Paint = 1,

    /// <summary>The person's coat or shirt.</summary>
    Shirt = 2,

    /// <summary>The person's trousers.</summary>
    Trousers = 3,

    /// <summary>Face and hands.</summary>
    Skin = 4,

    /// <summary>Hair.</summary>
    Hair = 5,

    /// <summary>A rear light: dark red, bright when the car brakes.</summary>
    TailLight = 6,

    /// <summary>Windows: dark and glossy.</summary>
    Glass = 7,

    /// <summary>A headlight: pale and faintly lit.</summary>
    HeadLight = 8,

    /// <summary>The bicycle's frame.</summary>
    Frame = 9,
}
