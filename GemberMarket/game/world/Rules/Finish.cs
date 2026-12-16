namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// What a generated surface is made of, as on a model layout (W3b): the scenery shader (materials/scenery.gdshader)
/// draws each finish's moulded relief, grain and sheen over the surface's paint colour. A surface carries its finish
/// in its vertex colour's alpha (Geometry/FinishTag.cs); the order here is the shader's, so add new finishes at the end.
/// </summary>
internal enum Finish
{
    /// <summary>Painted plastic with no relief: trims, frames, doors, signs.</summary>
    None = 0,

    /// <summary>Flocked grass: fibres in uneven tones, patches and bare earth.</summary>
    Flock,

    /// <summary>Smooth plaster with a fine sandy grain: roads and yards.</summary>
    Plaster,

    /// <summary>Loose gravel.</summary>
    Gravel,

    /// <summary>Brickwork moulded in courses, each brick its own shade.</summary>
    Brick,

    /// <summary>Rendered walls: painted plaster with a faint mottle.</summary>
    Render,

    /// <summary>Roof tiles in overlapping courses.</summary>
    Tile,

    /// <summary>Slates or shingles in thin, staggered courses.</summary>
    Slate,

    /// <summary>Street bricks laid in herringbone.</summary>
    Clinker,

    /// <summary>Square stone setts, as on a market square.</summary>
    Setts,

    /// <summary>Square pavement slabs.</summary>
    Slabs,

    /// <summary>Dressed stone: copings, kerbs, sills.</summary>
    Stone,

    /// <summary>Wood with a grain.</summary>
    Wood,

    /// <summary>Painted cast iron or steel.</summary>
    Metal,
}
