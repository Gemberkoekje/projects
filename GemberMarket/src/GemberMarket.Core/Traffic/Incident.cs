using GemberMarket.Core.Causes;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Traffic;

/// <summary>
/// Something that slows traffic on some segments for a while (BUILD_BRIEF §6.3): an accident (sudden and
/// unforeseeable), roadworks or a local event (both announced ahead, so foreseeable). An accident's queue
/// spills back along its road with a smaller factor.
/// </summary>
public sealed class Incident
{
    private readonly double[] factors;

    private Incident(string id, IncidentKind kind, string road, int start, int end, int announcedAt, double[] factors)
    {
        if (end <= start)
        {
            throw new ArgumentException($"Incident '{id}' must end after it starts.", nameof(end));
        }

        Id = id;
        Kind = kind;
        Road = road;
        Start = start;
        End = end;
        AnnouncedAt = Math.Min(announcedAt, start);
        this.factors = factors;
    }

    /// <summary>The incident's id, for causes and notes.</summary>
    public string Id { get; }

    /// <summary>Accident, roadworks or local event.</summary>
    public IncidentKind Kind { get; }

    /// <summary>The name of the road it's on, for bulletins and notes.</summary>
    public string Road { get; }

    /// <summary>When it starts, in game seconds.</summary>
    public int Start { get; }

    /// <summary>When it ends (exclusive), in game seconds.</summary>
    public int End { get; }

    /// <summary>When it becomes public knowledge: the start for an accident, days ahead for the others.</summary>
    public int AnnouncedAt { get; }

    /// <summary>Roadworks and local events are announced ahead; accidents are not.</summary>
    public bool Foreseeable => Kind != IncidentKind.Accident;

    /// <summary>The cause its delays carry.</summary>
    public CauseKind Cause => Kind switch
    {
        IncidentKind.Accident => CauseKind.Accident,
        IncidentKind.Roadworks => CauseKind.Roadworks,
        IncidentKind.LocalEvent => CauseKind.LocalEvent,
        _ => throw new InvalidOperationException($"Incident '{Id}' has no kind."),
    };

    /// <summary>Whether it is going on at a time.</summary>
    /// <param name="time">Game seconds.</param>
    /// <returns>True from the start up to the end.</returns>
    public bool IsActive(int time) => time >= Start && time < End;

    /// <summary>Its factor on a segment while active: 1 where it doesn't reach.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>The factor.</returns>
    public double FactorOn(int segment) => factors[segment];

    /// <summary>Whether it slows a segment.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>True on the incident's own segments and its queue.</returns>
    public bool Affects(int segment) => factors[segment] > 1;

    /// <summary>An accident on one segment, with its queue spilling back along the same road both ways.</summary>
    /// <param name="map">The map.</param>
    /// <param name="traffic">The accident and spillback factors and the queue's length.</param>
    /// <param name="id">The incident's id.</param>
    /// <param name="segment">The segment it happens on.</param>
    /// <param name="start">When it happens.</param>
    /// <param name="end">When the road is clear again.</param>
    /// <returns>The incident.</returns>
    public static Incident Accident(RoadMap map, TrafficBalance traffic, string id, int segment, int start, int end)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(traffic);
        var factors = Ones(map.SegmentCount);
        foreach (var queued in Spillback(map, segment, traffic.SpillbackMetres))
        {
            factors[queued] = traffic.AccidentSpillbackFactor;
        }

        factors[segment] = traffic.AccidentFactor;
        return new Incident(id, IncidentKind.Accident, map.Segment(segment).Name, start, end, start, factors);
    }

    /// <summary>Foreseeable roadworks or a local event on some segments, announced ahead.</summary>
    /// <param name="map">The map.</param>
    /// <param name="traffic">The roadworks and local-event factors.</param>
    /// <param name="id">The incident's id.</param>
    /// <param name="kind">Roadworks or local event.</param>
    /// <param name="segments">The segments it slows.</param>
    /// <param name="start">When it starts.</param>
    /// <param name="end">When it ends.</param>
    /// <param name="announcedAt">When it was announced; at the latest, its start.</param>
    /// <returns>The incident.</returns>
    public static Incident Announced(
        RoadMap map, TrafficBalance traffic, string id, IncidentKind kind, IReadOnlyList<int> segments, int start, int end, int announcedAt)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(traffic);
        ArgumentNullException.ThrowIfNull(segments);
        if (segments.Count == 0)
        {
            throw new ArgumentException($"Incident '{id}' needs at least one segment.", nameof(segments));
        }

        var factor = kind switch
        {
            IncidentKind.Roadworks => traffic.RoadworksFactor,
            IncidentKind.LocalEvent => traffic.LocalEventFactor,
            _ => throw new ArgumentException("Only roadworks and local events are announced.", nameof(kind)),
        };
        var factors = Ones(map.SegmentCount);
        foreach (var segment in segments)
        {
            factors[segment] = factor;
        }

        return new Incident(id, kind, map.Segment(segments[0]).Name, start, end, announcedAt, factors);
    }

    // The segments of the same road within `metres` of the accident segment's ends, walking outwards.
    private static List<int> Spillback(RoadMap map, int segment, double metres)
    {
        var road = map.Segment(segment).Name;
        var queue = new List<int>();
        var reached = new Dictionary<int, double>
        {
            [map.SegmentFrom(segment)] = 0,
            [map.SegmentTo(segment)] = 0,
        };
        var frontier = new Queue<int>(reached.Keys);
        while (frontier.Count > 0)
        {
            var node = frontier.Dequeue();
            for (var s = 0; s < map.SegmentCount; s++)
            {
                if (s == segment || queue.Contains(s) || map.Segment(s).Name != road)
                {
                    continue;
                }

                var other = map.SegmentFrom(s) == node ? map.SegmentTo(s) : map.SegmentTo(s) == node ? map.SegmentFrom(s) : -1;
                if (other < 0 || reached[node] >= metres)
                {
                    continue;
                }

                queue.Add(s);
                var distance = reached[node] + map.SegmentLength(s);
                if (!reached.TryGetValue(other, out var known) || distance < known)
                {
                    reached[other] = distance;
                    frontier.Enqueue(other);
                }
            }
        }

        return queue;
    }

    private static double[] Ones(int count)
    {
        var ones = new double[count];
        Array.Fill(ones, 1.0);
        return ones;
    }
}
