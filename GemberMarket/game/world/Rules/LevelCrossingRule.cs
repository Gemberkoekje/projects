namespace GemberMarket.Presentation.World.Rules;

/// <summary>A level crossing with half barriers.</summary>
internal sealed record LevelCrossingRule
{
    /// <summary>Where along the railway it is.</summary>
    public required double At { get; init; }

    /// <summary>How many seconds before a train is there the lights start to flash.</summary>
    public required double ClosesBefore { get; init; }

    /// <summary>How many seconds after it has gone they stop.</summary>
    public required double OpensAfter { get; init; }
}
