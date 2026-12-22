namespace GemberMarket.Presentation.World.Buildings;

/// <summary>What the ground round a house is laid out as.</summary>
internal enum YardKind
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>A back garden: a lawn inside hedges or fences.</summary>
    Garden,

    /// <summary>A walled, paved yard in an old town.</summary>
    Court,

    /// <summary>A front garden between the house and the pavement.</summary>
    Front,

    /// <summary>The paved strip between a shop's front and the pavement.</summary>
    Forecourt,
}
