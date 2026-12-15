namespace GemberMarket.Presentation.World.Rules;

/// <summary>The body shapes the code can build a car in.</summary>
internal enum CarShape
{
    None = 0,

    /// <summary>A small car with a steep tailgate.</summary>
    Hatchback,

    /// <summary>A saloon with a boot.</summary>
    Sedan,

    /// <summary>A long roof down to a steep tailgate.</summary>
    Estate,

    /// <summary>A short, tall city car.</summary>
    CityCar,

    /// <summary>A small panel van: a tall box behind a short bonnet.</summary>
    Van,
}
