namespace GemberMarket.StreetLife;

/// <summary>What a stretch of the street network is for.</summary>
public enum WayKind
{
    None = 0,

    /// <summary>A lane between two junctions, for cars, and for cyclists where the road has no bike lanes.</summary>
    Lane,

    /// <summary>Across a junction from one lane to another.</summary>
    Turn,

    /// <summary>A bike lane between two junctions.</summary>
    BikeLane,

    /// <summary>Across a junction from or to a bike lane.</summary>
    BikeTurn,

    /// <summary>A pavement between two junctions, walked one way.</summary>
    Pavement,

    /// <summary>Round the corner between two pavements, or back the way one came.</summary>
    Corner,

    /// <summary>Over the road from kerb to kerb.</summary>
    Crossing,
}
