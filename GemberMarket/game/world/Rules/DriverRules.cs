namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// How one kind of road user follows the one in front (the intelligent driver model): speeds in km/h, accelerations
/// in m/s², distances in metres, times in game seconds.
/// </summary>
internal sealed record DriverRules
{
    /// <summary>Own cruising speed; 0 means the road's free-flow speed.</summary>
    public required double Speed { get; init; }

    /// <summary>How hard they speed up.</summary>
    public required double Accel { get; init; }

    /// <summary>How hard they like to brake.</summary>
    public required double Brake { get; init; }

    /// <summary>The time gap they keep to the one in front.</summary>
    public required double Headway { get; init; }

    /// <summary>The gap they leave when standing in a queue.</summary>
    public required double MinGap { get; init; }

    /// <summary>How much one driver's wished-for speed differs from the next, as a share (0.1 is ±10 %).</summary>
    public required double Spread { get; init; }

    /// <summary>How far right of the lane's middle they keep, in metres.</summary>
    public required double Kerb { get; init; }

    /// <summary>How far one drives or rides through the street before heading for the nearest way out, in metres.</summary>
    public required ValueRange Trip { get; init; }
}
