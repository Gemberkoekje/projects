using GemberMarket.Core.Content;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Staff;

/// <summary>A driver during a scenario: meters and today's hours (BUILD_BRIEF §6.8).</summary>
internal sealed class DriverState
{
    public DriverState(int index, DriverEntry entry, double trust, TrafficKnowledge knowledge)
    {
        Index = index;
        Entry = entry;
        Trust = trust;
        Knowledge = knowledge;
    }

    public int Index { get; }

    public DriverEntry Entry { get; }

    public double Fatigue { get; set; }

    public double Trust { get; set; }

    /// <summary>What they know of today's traffic, shared by every vehicle they drive today.</summary>
    public TrafficKnowledge Knowledge { get; set; }

    /// <summary>The trip they are on, or −1.</summary>
    public int BusyTrip { get; set; } = -1;

    /// <summary>Game seconds today's first loading started, or −1 on a day off.</summary>
    public int ShiftStart { get; set; } = -1;

    public int ShiftEnd { get; set; } = -1;

    public int DrivingToday { get; set; }

    /// <summary>Driving since the last break or a long enough wait.</summary>
    public int SinceBreak { get; set; }

    public bool EarlyYesterday { get; set; }
}
