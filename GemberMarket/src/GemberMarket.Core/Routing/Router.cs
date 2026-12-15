using GemberMarket.Core.Game;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Routing;

/// <summary>
/// Time-dependent shortest paths (BUILD_BRIEF §6.4): Dijkstra over the road graph, where each arc's cost is
/// what the driver expects it to take when they'd reach it. Cost = typical + λ × (worst − typical), times
/// a penalty on roads the driver doesn't know; arcs the vehicle may not enter at that hour are skipped.
/// The buffers are made once, so planning a route doesn't allocate.
/// </summary>
public sealed class Router
{
    private readonly RoadGraph graph;
    private readonly ITrafficModel model;
    private readonly double[] cost;
    private readonly double[] arrival;
    private readonly int[] viaArc;
    private readonly int[] stamp;
    private readonly bool[] settled;
    private readonly double[] heapCost;
    private readonly int[] heapNode;
    private int generation;
    private int heapCount;

    /// <summary>A router for a graph and the traffic on it.</summary>
    /// <param name="graph">The road graph.</param>
    /// <param name="model">The traffic model the estimates come from.</param>
    public Router(RoadGraph graph, ITrafficModel model)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(model);
        this.graph = graph;
        this.model = model;
        var nodes = graph.Map.NodeCount;
        cost = new double[nodes];
        arrival = new double[nodes];
        viaArc = new int[nodes];
        stamp = new int[nodes];
        settled = new bool[nodes];
        heapCost = new double[graph.ArcCount + 1];
        heapNode = new int[graph.ArcCount + 1];
    }

    /// <summary>The graph it routes on.</summary>
    public RoadGraph Graph => graph;

    /// <summary>The traffic model it estimates with.</summary>
    public ITrafficModel Model => model;

    /// <summary>Plans the driver's route from one node to another, leaving at a time.</summary>
    /// <param name="from">The start node.</param>
    /// <param name="to">The destination node.</param>
    /// <param name="depart">Game seconds when they leave <paramref name="from"/>.</param>
    /// <param name="now">Game seconds now, when they plan (for what has been announced).</param>
    /// <param name="driver">The driver, vehicle and knowledge.</param>
    /// <param name="plan">Filled with the route.</param>
    /// <returns>False when no legal route exists.</returns>
    public bool TryPlan(int from, int to, int depart, int now, DriverProfile driver, RoutePlan plan)
    {
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(plan);
        plan.Start(depart);
        if (from == to)
        {
            plan.Finish();
            return true;
        }

        generation++;
        heapCount = 0;
        Reach(from, 0, depart, -1);
        while (heapCount > 0)
        {
            var node = Pop(out var nodeCost);
            if (settled[node] || nodeCost > cost[node])
            {
                continue;
            }

            settled[node] = true;
            if (node == to)
            {
                break;
            }

            var at = arrival[node];
            var entry = (int)at;
            for (var arc = graph.FirstArc(node); arc < graph.EndArc(node); arc++)
            {
                var target = graph.Target(arc);
                if (stamp[target] == generation && settled[target])
                {
                    continue;
                }

                var segment = graph.Segment(arc);
                if (!driver.Vehicle.MayEnter(graph.Map.Segment(segment).Access, GameTime.TimeOfDay(entry)))
                {
                    continue;
                }

                var estimate = model.Estimate(segment, entry, now, driver.Knowledge);
                var step = estimate.Typical + (driver.SpreadWeight * (estimate.Worst - estimate.Typical));
                if (!driver.Knows(segment))
                {
                    step *= driver.UnknownRoadPenalty;
                }

                var reached = nodeCost + step;
                if (stamp[target] != generation || reached < cost[target])
                {
                    Reach(target, reached, at + estimate.Typical, arc);
                }
            }
        }

        if (stamp[to] != generation || !settled[to])
        {
            return false;
        }

        // Walk back from the destination; the estimates are taken again at each step's own entry time.
        for (var node = to; node != from; node = graph.Source(viaArc[node]))
        {
            var arc = viaArc[node];
            var source = graph.Source(arc);
            plan.Prepend(arc, model.Estimate(graph.Segment(arc), (int)arrival[source], now, driver.Knowledge));
        }

        plan.Finish();
        return true;
    }

    private void Reach(int node, double nodeCost, double at, int arc)
    {
        if (stamp[node] != generation)
        {
            stamp[node] = generation;
            settled[node] = false;
        }

        cost[node] = nodeCost;
        arrival[node] = at;
        viaArc[node] = arc;
        Push(nodeCost, node);
    }

    private void Push(double key, int node)
    {
        var i = heapCount++;
        while (i > 0)
        {
            var parent = (i - 1) / 2;
            if (heapCost[parent] <= key)
            {
                break;
            }

            heapCost[i] = heapCost[parent];
            heapNode[i] = heapNode[parent];
            i = parent;
        }

        heapCost[i] = key;
        heapNode[i] = node;
    }

    private int Pop(out double key)
    {
        var top = heapNode[0];
        key = heapCost[0];
        var lastKey = heapCost[--heapCount];
        var lastNode = heapNode[heapCount];
        var i = 0;
        while (true)
        {
            var child = (2 * i) + 1;
            if (child >= heapCount)
            {
                break;
            }

            if (child + 1 < heapCount && heapCost[child + 1] < heapCost[child])
            {
                child++;
            }

            if (heapCost[child] >= lastKey)
            {
                break;
            }

            heapCost[i] = heapCost[child];
            heapNode[i] = heapNode[child];
            i = child;
        }

        heapCost[i] = lastKey;
        heapNode[i] = lastNode;
        return top;
    }
}
