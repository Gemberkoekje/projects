namespace GemberMarket.Core.Game;

/// <summary>A trip as the planner expects it: typical times from the control room's view of the traffic.</summary>
internal sealed class TripEstimate
{
    public TripEstimate(Trip trip, int stops)
    {
        Trip = trip;
        Arrival = new int[stops];
        Done = new int[stops];
        AfterSlot = new bool[stops];
    }

    public Trip Trip { get; }

    public int LoadStart { get; set; }

    public int[] Arrival { get; }

    public int[] Done { get; }

    public bool[] AfterSlot { get; }

    public int Return { get; set; }

    public int DrivingSeconds { get; set; }

    public double Metres { get; set; }

    /// <summary>The stop no legal route reaches, or −1; the depot's index is the stop count.</summary>
    public int NoRoute { get; set; } = -1;
}
