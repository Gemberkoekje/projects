using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Routing;

/// <summary>
/// A planned route: the arcs to drive with their expected entry times and estimates. Reused between plans,
/// with room for every arc of the graph, so planning doesn't allocate.
/// </summary>
public sealed class RoutePlan
{
    private readonly int[] arcs;
    private readonly int[] entries;
    private readonly TravelEstimate[] legs;

    /// <summary>An empty plan with room for a route over every arc of a graph.</summary>
    /// <param name="graph">The graph.</param>
    public RoutePlan(RoadGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        arcs = new int[graph.ArcCount];
        entries = new int[graph.ArcCount];
        legs = new TravelEstimate[graph.ArcCount];
    }

    /// <summary>How many arcs the route has.</summary>
    public int Count { get; private set; }

    /// <summary>When the plan starts, in game seconds.</summary>
    public int Depart { get; private set; }

    /// <summary>The typical and worst-case time of the whole route.</summary>
    public TravelEstimate Total { get; private set; }

    /// <summary>The arc driven at a step.</summary>
    /// <param name="index">The step, from 0.</param>
    /// <returns>The arc's index.</returns>
    public int Arc(int index) => arcs[index];

    /// <summary>The expected game time of entering the step's arc.</summary>
    /// <param name="index">The step.</param>
    /// <returns>Game seconds.</returns>
    public int EntryTime(int index) => entries[index];

    /// <summary>The step's estimate.</summary>
    /// <param name="index">The step.</param>
    /// <returns>Typical and worst-case seconds.</returns>
    public TravelEstimate Leg(int index) => legs[index];

    /// <summary>Copies another plan into this one.</summary>
    /// <param name="other">The plan to copy.</param>
    public void CopyFrom(RoutePlan other)
    {
        ArgumentNullException.ThrowIfNull(other);
        Array.Copy(other.arcs, arcs, other.Count);
        Array.Copy(other.entries, entries, other.Count);
        Array.Copy(other.legs, legs, other.Count);
        Count = other.Count;
        Depart = other.Depart;
        Total = other.Total;
    }

    internal void Start(int depart)
    {
        Count = 0;
        Depart = depart;
        Total = default;
    }

    // Steps arrive last to first while walking back from the destination; Finish puts them in order.
    internal void Prepend(int arc, TravelEstimate leg)
    {
        arcs[Count] = arc;
        legs[Count] = leg;
        Count++;
    }

    internal void Finish()
    {
        Array.Reverse(arcs, 0, Count);
        Array.Reverse(legs, 0, Count);
        var at = (double)Depart;
        var total = default(TravelEstimate);
        for (var i = 0; i < Count; i++)
        {
            entries[i] = (int)at;
            at += legs[i].Typical;
            total += legs[i];
        }

        Total = total;
    }
}
