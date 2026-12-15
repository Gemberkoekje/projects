using GemberMarket.Core.Fleet;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Staff;

namespace GemberMarket.Core.Game;

/// <summary>One trip from the depot past its stops and back (BUILD_BRIEF §6.7).</summary>
internal sealed class Trip
{
    public Trip(int index, string id, int day, VehicleState vehicle, DriverState driver, int depart)
    {
        Index = index;
        Id = id;
        Day = day;
        Vehicle = vehicle;
        Driver = driver;
        Depart = depart;
    }

    /// <summary>Its index in the session's trip list.</summary>
    public int Index { get; }

    public string Id { get; }

    /// <summary>The game day, from 0.</summary>
    public int Day { get; }

    public VehicleState Vehicle { get; set; }

    public DriverState Driver { get; set; }

    /// <summary>Planned departure from the depot, loaded, in game seconds.</summary>
    public int Depart { get; set; }

    public List<TripStop> Stops { get; } = [];

    public TripStatus Status { get; set; } = TripStatus.Planned;

    public bool Deleted { get; set; }

    /// <summary>Set at StartDay from the plan.</summary>
    public int PlannedLoadStart { get; set; }

    public int PlannedReturn { get; set; }

    public double PlannedKm { get; set; }

    /// <summary>The stop being driven to, waited at or unloaded at; <see cref="Stops"/>' count while returning.</summary>
    public int StopIndex { get; set; }

    /// <summary>The drive to each stop and back to the depot so far; the last one is under way while driving.</summary>
    public List<DriveProgress> Drives { get; } = [];

    /// <summary>The root causes of delay so far, from leaving late to rush hour and breaks.</summary>
    public List<int> Ledger { get; } = [];

    public int LoadStart { get; set; } = -1;

    public int Departed { get; set; } = -1;

    public int Returned { get; set; } = -1;

    public double Metres { get; set; }

    public bool Back => Status == TripStatus.Back;
}
