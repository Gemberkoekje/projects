namespace GemberMarket.Presentation.World.Rules;

/// <summary>Canals and the moat: the water level below the quays and the walls around it.</summary>
internal sealed record WaterRules
{
    /// <summary>The water surface's height; the quays are at 0.</summary>
    public required double Level { get; init; }

    /// <summary>The brick of the canal walls.</summary>
    public required string Wall { get; init; }

    /// <summary>The stone along the top of the walls.</summary>
    public required string Coping { get; init; }

    /// <summary>Width of the quay's stone coping, in metres.</summary>
    public required double CopingWidth { get; init; }

    /// <summary>Height of the coping above the quay, in metres.</summary>
    public required double CopingHeight { get; init; }
}
