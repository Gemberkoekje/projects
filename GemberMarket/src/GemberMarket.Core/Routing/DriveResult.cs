using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Routing;

/// <summary>A whole drive: the legs, the events and notes, and the delay by cause.</summary>
public sealed class DriveResult
{
    /// <summary>Game seconds on leaving.</summary>
    public required int Depart { get; init; }

    /// <summary>Game seconds on arriving, or when the driver got stuck.</summary>
    public required int End { get; init; }

    /// <summary>True when the driver reached the destination.</summary>
    public required bool Arrived { get; init; }

    /// <summary>The first plan's typical and worst-case time, as the planner would show it.</summary>
    public required TravelEstimate Planned { get; init; }

    /// <summary>The segments driven, in order.</summary>
    public required IReadOnlyList<DriveLeg> Legs { get; init; }

    /// <summary>What happened, in order.</summary>
    public required IReadOnlyList<DriveEvent> Events { get; init; }

    /// <summary>The time the legs take on an empty road.</summary>
    public required double FreeFlowSeconds { get; init; }

    /// <summary>The time beyond free flow, by cause, over every leg.</summary>
    public required DelaySplit Delay { get; init; }

    /// <summary>How long the drive took.</summary>
    public int Seconds => End - Depart;
}
