using GemberMarket.Core.Map;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Heights of the flat ground layers, a few millimetres apart: each layer is drawn whole and the one above
/// covers it where they overlap (a square over the old town, a carriageway over its pavement), which is much
/// simpler than cutting every junction exactly. A few millimetres is far below what the camera can see.
/// </summary>
internal static class Layers
{
    /// <summary>The meadow everywhere outside the areas.</summary>
    public const float Meadow = 0;

    /// <summary>The ground of a map area, by kind: parks above the old town's gardens above the countryside.</summary>
    public static float Area(AreaKind kind) => kind switch
    {
        AreaKind.Rural => 0.004f,
        AreaKind.Suburb or AreaKind.Village or AreaKind.BusinessPark => 0.008f,
        AreaKind.OldTown => 0.012f,
        AreaKind.Park => 0.016f,
        AreaKind.Square => 0.034f,
        _ => 0.002f,
    };

    /// <summary>The top of a bridge's brickwork, under its footway.</summary>
    public const float BridgeTop = 0.02f;

    /// <summary>A paved yard on a lot, such as the depot's (world/placements.json).</summary>
    public const float Yard = 0.024f;

    /// <summary>Pavements, out to the building line.</summary>
    public const float Pavement = 0.03f;

    /// <summary>A bridge's footway.</summary>
    public const float BridgeDeck = 0.032f;

    /// <summary>A carriageway and its bike lanes; busier road types lie on top where they meet.</summary>
    public static float Carriageway(int priority) => 0.04f + (0.004f * priority);

    /// <summary>Painted lines.</summary>
    public const float Marking = 0.064f;
}
