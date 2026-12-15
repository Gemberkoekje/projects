using GemberMarket.Core.Content;

namespace GemberMarket.Core.Fleet;

/// <summary>A vehicle of the scenario's fleet during a scenario.</summary>
internal sealed class VehicleState
{
    public VehicleState(int index, FleetEntry entry, VehicleTypeEntry type)
    {
        Index = index;
        Entry = entry;
        Type = type;
        Class = VehicleClass.Of(type);
        ChargeKm = type.RangeKm;
    }

    public int Index { get; }

    public FleetEntry Entry { get; }

    public VehicleTypeEntry Type { get; }

    public VehicleClass Class { get; }

    /// <summary>The trip it is on, or −1 at the depot.</summary>
    public int BusyTrip { get; set; } = -1;

    /// <summary>An electric vehicle's charge, in kilometres.</summary>
    public double ChargeKm { get; set; }

    /// <summary>Game seconds it last came back to the depot, for charging.</summary>
    public int BackSince { get; set; }
}
