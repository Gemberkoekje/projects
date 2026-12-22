namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// What a face is made of. <see cref="MeshBuilder"/> writes it into the vertex colour's alpha and
/// world/shaders/surface.gdshader draws the matching pattern, so the numbers must stay the same in both.
/// </summary>
internal enum SurfaceKind
{
    /// <summary>Paint, metal and everything without a pattern.</summary>
    None = 0,

    /// <summary>Brick walls.</summary>
    Brick = 1,

    /// <summary>Painted or plastered walls.</summary>
    Render = 2,

    /// <summary>Roofs of clay pantiles.</summary>
    RoofTile = 3,

    /// <summary>Slate roofs.</summary>
    Slate = 4,

    /// <summary>Streets of clinkers laid in herringbone.</summary>
    Clinker = 5,

    /// <summary>Pavement slabs.</summary>
    Slab = 6,

    /// <summary>Asphalt roads and bike lanes.</summary>
    Asphalt = 7,

    /// <summary>Lawns and meadows.</summary>
    Grass = 8,

    /// <summary>Dressed stone: copings, steps, sills.</summary>
    Stone = 9,

    /// <summary>The small setts of a market square.</summary>
    Sett = 10,

    /// <summary>Gravelled flat roofs.</summary>
    Gravel = 11,

    /// <summary>Planks.</summary>
    Wood = 12,

    /// <summary>Crops in rows.</summary>
    Field = 13,

    /// <summary>Hedges, ivy and window boxes.</summary>
    Hedge = 14,

    /// <summary>The beach's sand.</summary>
    Sand = 15,

    /// <summary>Dunes: grass, with sand showing through it.</summary>
    Dune = 16,

    /// <summary>A bed of flowering bulbs, in rows with sand between them.</summary>
    Bulbs = 17,
}
