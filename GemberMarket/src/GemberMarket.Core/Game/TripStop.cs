using GemberMarket.Core.Goods;
using GemberMarket.Core.Stores;

namespace GemberMarket.Core.Game;

/// <summary>A store on a trip: what the plan drops there and what happened.</summary>
internal sealed class TripStop
{
    public TripStop(StoreState store)
    {
        Store = store;
    }

    public StoreState Store { get; }

    public List<StopLoad> Loads { get; } = [];

    /// <summary>Game seconds the plan reaches the store, waits for its slot and is done; set at StartDay.</summary>
    public int PlannedArrival { get; set; }

    public int PlannedDone { get; set; }

    /// <summary>True when the plan reaches the store after its last slot.</summary>
    public bool PlannedAfterSlot { get; set; }

    /// <summary>What was loaded for this stop, per scenario line, oldest first; refused goods stay here.</summary>
    public List<Batch>[] Cargo { get; set; } = [];

    public StopState State { get; set; } = StopState.Pending;

    public int Arrival { get; set; } = -1;

    public int UnloadStart { get; set; } = -1;

    public int UnloadEnd { get; set; } = -1;

    public int Cases(int line)
    {
        foreach (var load in Loads)
        {
            if (load.Line == line)
            {
                return load.Cases;
            }
        }

        return 0;
    }
}
