namespace GemberMarket.Presentation.World.Rules;

/// <summary>What a take's start is counted from.</summary>
internal enum TakeMoment
{
    None = 0,

    /// <summary>The vehicle sets off.</summary>
    Leaving,

    /// <summary>It passes a point of a segment.</summary>
    Passing,

    /// <summary>It starts to unload, at its first stop.</summary>
    Unloading,
}
