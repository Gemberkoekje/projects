using GemberMarket.Core.Causes;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Core.Text;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Routing;

/// <summary>
/// Drives a driver from one node to another through the traffic model (BUILD_BRIEF §6.4). The driver picks
/// roads with what they know, hears their station's bulletins on the way, and re-plans at the next junction
/// whenever they learn something. Driving onto a queue they didn't know of, they see it, learn the incident
/// and radio it in. Delay from an incident that was on the radio before they reached it, but that they
/// hadn't heard, is put down to <see cref="CauseKind.DriverUninformed"/>.
/// </summary>
public sealed class DriveSimulator
{
    private readonly Router router;
    private readonly TrafficRadio radio;
    private readonly DriverNotesFile notes;
    private readonly int jamLevel;
    private readonly RoutePlan plan;
    private readonly RoutePlan previous;

    /// <summary>A simulator over a router's graph and traffic.</summary>
    /// <param name="router">The router drivers plan with.</param>
    /// <param name="radio">The radio they listen to.</param>
    /// <param name="content">The note templates and the jam level.</param>
    public DriveSimulator(Router router, TrafficRadio radio, TrafficContent content)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(radio);
        ArgumentNullException.ThrowIfNull(content);
        this.router = router;
        this.radio = radio;
        notes = content.DriverNotes;
        jamLevel = content.Balance.Radio.AdvisoryJamLevel;
        plan = new RoutePlan(router.Graph);
        previous = new RoutePlan(router.Graph);
    }

    private RoadGraph Graph => router.Graph;

    private ITrafficModel Model => router.Model;

    private RoadMap Map => router.Graph.Map;

    /// <summary>Drives from one node to another, leaving at a time.</summary>
    /// <param name="driver">The driver, vehicle and knowledge; the knowledge changes as they drive.</param>
    /// <param name="from">The start node.</param>
    /// <param name="to">The destination node.</param>
    /// <param name="depart">Game seconds on leaving.</param>
    /// <param name="place">The destination's name, for notes.</param>
    /// <returns>What happened.</returns>
    public DriveResult Drive(DriverProfile driver, int from, int to, int depart, string place)
    {
        ArgumentNullException.ThrowIfNull(driver);
        var knowledge = driver.Knowledge;
        var who = driver.Driver.Name.Split(' ')[0];
        var events = new List<DriveEvent>();
        var legs = new List<DriveLeg>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var delay = default(DelaySplit);
        var freeFlow = 0.0;
        var time = depart;
        var node = from;
        var arrived = false;
        var planned = default(TravelEstimate);
        if (router.TryPlan(node, to, time, time, driver, plan))
        {
            planned = plan.Total;
            events.Add(new DriveEvent(time, DriveEventKind.Departed, -1, "", ViaNote(who, plan)));
            arrived = Run();
        }

        if (!arrived)
        {
            events.Add(new DriveEvent(time, DriveEventKind.Stuck, -1, "", TextTemplate.Fill(notes.Stuck, ("driver", who), ("place", place))));
        }
        else
        {
            events.Add(new DriveEvent(time, DriveEventKind.Arrived, -1, "", ""));
        }

        return new DriveResult
        {
            Depart = depart,
            End = time,
            Arrived = arrived,
            Planned = planned,
            Legs = legs,
            Events = events,
            FreeFlowSeconds = freeFlow,
            Delay = delay,
        };

        bool Run()
        {
            var step = 0;
            var version = knowledge.Version;
            for (var guard = 0; node != to; guard++)
            {
                if (guard > Graph.ArcCount * 4)
                {
                    throw new InvalidOperationException($"{who} drove more than {Graph.ArcCount * 4} segments without arriving.");
                }

                if (knowledge.Version != version)
                {
                    version = knowledge.Version;
                    previous.CopyFrom(plan);
                    var previousStep = step;
                    if (!router.TryPlan(node, to, time, time, driver, plan))
                    {
                        return false;
                    }

                    step = 0;
                    if (Differs(previousStep))
                    {
                        events.Add(new DriveEvent(time, DriveEventKind.Rerouted, -1, "", RerouteNote(who, previousStep, time, knowledge)));
                    }
                }

                var arc = plan.Arc(step++);
                var segment = Graph.Segment(arc);
                var leg = Model.SplitDelay(segment, time);
                See(segment, ref leg);
                var exit = time + Math.Max(1, (int)Math.Round(Model.TravelSeconds(segment, time)));
                for (var at = radio.NextAiring(time, driver.Driver.Radio); at <= exit; at = radio.NextAiring(at, driver.Driver.Radio))
                {
                    var bulletin = radio.Bulletin(at, driver.Driver.Radio);
                    if (radio.Hear(bulletin, knowledge))
                    {
                        events.Add(new DriveEvent(at, DriveEventKind.HeardBulletin, -1, "", bulletin.Text));
                    }
                }

                legs.Add(new DriveLeg(arc, segment, time, exit, Model.FreeFlowSeconds(segment), leg));
                delay.Add(leg);
                freeFlow += Model.FreeFlowSeconds(segment);
                time = exit;
                node = Graph.Target(arc);
            }

            return true;
        }

        // What the driver finds driving onto a segment: queues they didn't know of, and jams.
        void See(int segment, ref DelaySplit leg)
        {
            var incidents = Model.Incidents;
            for (var i = 0; i < incidents.Count; i++)
            {
                var incident = incidents[i];
                if (!incident.IsActive(time) || !incident.Affects(segment) || knowledge.Expects(incident, i, time, time))
                {
                    continue;
                }

                if (radio.FirstAired(incident) <= time)
                {
                    leg.Recause(incident.Id, CauseKind.DriverUninformed);
                }

                knowledge.Learn(i, IncidentAwareness.Active);
                if (seen.Add(incident.Id))
                {
                    events.Add(new DriveEvent(time, DriveEventKind.SawQueue, segment, incident.Id, TextTemplate.Fill(
                        notes.Queue, ("driver", who), ("road", incident.Road), ("reason", Reason(incident.Kind)))));
                }
            }

            // A jam is rush hour: a queue an incident explains was reported as the incident above.
            var road = Map.Segment(segment).Name;
            if (Model.CongestionLevel(segment, time) >= jamLevel
                && !incidents.Any(i => i.IsActive(time) && i.Affects(segment))
                && knowledge.ReportJam(segment, Model.RushHourFactor(segment, time), time, time + radio.AdvisoryInterval)
                && seen.Add($"jam {road}"))
            {
                events.Add(new DriveEvent(time, DriveEventKind.SawQueue, segment, "", TextTemplate.Fill(
                    notes.Queue, ("driver", who), ("road", road), ("reason", notes.Reasons.Jam))));
            }
        }
    }

    private bool Differs(int previousStep)
    {
        if (previous.Count - previousStep != plan.Count)
        {
            return true;
        }

        for (var i = 0; i < plan.Count; i++)
        {
            if (previous.Arc(previousStep + i) != plan.Arc(i))
            {
                return true;
            }
        }

        return false;
    }

    // "Skipping X, there's Y": the road on the old plan that the news made slowest, and what made it so.
    private string RerouteNote(string who, int previousStep, int now, TrafficKnowledge knowledge)
    {
        var worst = -1;
        var worstIncrease = 1.0;
        for (var i = previousStep; i < previous.Count; i++)
        {
            var segment = Graph.Segment(previous.Arc(i));
            var increase = Model.Estimate(segment, previous.EntryTime(i), now, knowledge).Typical - previous.Leg(i).Typical;
            if (increase > worstIncrease)
            {
                worst = i;
                worstIncrease = increase;
            }
        }

        if (worst < 0)
        {
            return ViaNote(who, plan);
        }

        var worstSegment = Graph.Segment(previous.Arc(worst));
        var entry = previous.EntryTime(worst);
        var reason = notes.Reasons.Jam;
        var strongest = 1.0;
        var incidents = Model.Incidents;
        for (var i = 0; i < incidents.Count; i++)
        {
            if (incidents[i].FactorOn(worstSegment) > strongest && knowledge.Expects(incidents[i], i, entry, now))
            {
                strongest = incidents[i].FactorOn(worstSegment);
                reason = Reason(incidents[i].Kind);
            }
        }

        return TextTemplate.Fill(notes.Skipping, ("driver", who), ("road", Map.Segment(worstSegment).Name), ("reason", reason));
    }

    // "Via X, about N min", X being the road the plan spends longest on.
    private string ViaNote(string who, RoutePlan route)
    {
        var byRoad = new Dictionary<string, double>(StringComparer.Ordinal);
        for (var i = 0; i < route.Count; i++)
        {
            var road = Map.Segment(Graph.Segment(route.Arc(i))).Name;
            byRoad[road] = byRoad.GetValueOrDefault(road) + route.Leg(i).Typical;
        }

        var main = byRoad.Count == 0 ? "" : byRoad.MaxBy(r => r.Value).Key;
        var minutes = (int)Math.Round(route.Total.Typical / 60);
        return TextTemplate.Fill(
            notes.Via, ("driver", who), ("road", main), ("minutes", minutes.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    private string Reason(IncidentKind kind) => kind switch
    {
        IncidentKind.Accident => notes.Reasons.Accident,
        IncidentKind.Roadworks => notes.Reasons.Roadworks,
        IncidentKind.LocalEvent => notes.Reasons.LocalEvent,
        _ => notes.Reasons.Jam,
    };
}
