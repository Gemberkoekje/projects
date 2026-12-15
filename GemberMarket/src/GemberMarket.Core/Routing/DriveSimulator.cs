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
        previous = new RoutePlan(router.Graph);
    }

    private RoadGraph Graph => router.Graph;

    private ITrafficModel Model => router.Model;

    private RoadMap Map => router.Graph.Map;

    /// <summary>Drives from one node to another, leaving at a time, listening to the driver's radio on the way.</summary>
    /// <param name="driver">The driver, vehicle and knowledge; the knowledge changes as they drive.</param>
    /// <param name="from">The start node.</param>
    /// <param name="to">The destination node.</param>
    /// <param name="depart">Game seconds on leaving.</param>
    /// <param name="place">The destination's name, for notes.</param>
    /// <returns>What happened.</returns>
    public DriveResult Drive(DriverProfile driver, int from, int to, int depart, string place)
    {
        var progress = Begin(driver, from, to, depart, place, listen: true);
        while (progress.Status == DriveStatus.Driving)
        {
            Step(progress);
        }

        return progress.ToResult();
    }

    /// <summary>
    /// Starts a drive: the driver plans a route with what they know and notes it, or gets stuck if no legal route exists.
    /// Nothing is driven yet; each <see cref="Step"/> drives one segment.
    /// </summary>
    /// <param name="driver">The driver, vehicle and knowledge; the knowledge changes as they drive.</param>
    /// <param name="from">The start node.</param>
    /// <param name="to">The destination node.</param>
    /// <param name="depart">Game seconds on leaving.</param>
    /// <param name="place">The destination's name, for notes.</param>
    /// <param name="listen">
    /// True to play the driver's radio between junctions here; false when the caller airs the bulletins itself at their
    /// own times, as the game session does, so that its log stays in time order.
    /// </param>
    /// <returns>The drive, <see cref="DriveStatus.Driving"/> or <see cref="DriveStatus.Stuck"/>.</returns>
    public DriveProgress Begin(DriverProfile driver, int from, int to, int depart, string place, bool listen)
    {
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(place);
        var progress = new DriveProgress(driver, Graph, from, to, depart, place, listen);
        if (router.TryPlan(from, to, depart, depart, driver, progress.Plan))
        {
            progress.Planned = progress.Plan.Total;
            progress.Status = DriveStatus.Driving;
            progress.Add(new DriveEvent(depart, DriveEventKind.Departed, -1, "", ViaNote(progress.Who, progress.Plan)));
        }
        else
        {
            GetStuck(progress);
        }

        return progress;
    }

    /// <summary>
    /// At the node the drive has reached: arrives if it is the destination; otherwise re-plans if the driver has learnt
    /// something since the last plan, sees what is on the next segment, and drives it, fixing the exit time from the
    /// traffic model. Afterwards <see cref="DriveProgress.Time"/> is the moment the driver reaches the next node.
    /// </summary>
    /// <param name="progress">The drive; nothing happens unless it is <see cref="DriveStatus.Driving"/>.</param>
    public void Step(DriveProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (progress.Status != DriveStatus.Driving)
        {
            return;
        }

        var driver = progress.Driver;
        var knowledge = driver.Knowledge;
        var time = progress.Time;
        if (progress.Node == progress.To)
        {
            progress.Status = DriveStatus.Arrived;
            progress.Add(new DriveEvent(time, DriveEventKind.Arrived, -1, "", ""));
            return;
        }

        if (progress.Legs.Count > Graph.ArcCount * 4)
        {
            throw new InvalidOperationException($"{progress.Who} drove more than {Graph.ArcCount * 4} segments without arriving.");
        }

        if (knowledge.Version != progress.Version)
        {
            progress.Version = knowledge.Version;
            previous.CopyFrom(progress.Plan);
            var previousStep = progress.Step;
            if (!router.TryPlan(progress.Node, progress.To, time, time, driver, progress.Plan))
            {
                GetStuck(progress);
                return;
            }

            progress.Step = 0;
            if (Differs(previousStep, progress.Plan))
            {
                progress.Add(new DriveEvent(
                    time, DriveEventKind.Rerouted, -1, "", RerouteNote(progress.Who, previousStep, time, knowledge, progress.Plan)));
            }
        }

        var arc = progress.Plan.Arc(progress.Step++);
        var segment = Graph.Segment(arc);
        var leg = Model.SplitDelay(segment, time);
        See(progress, segment, ref leg);
        var exit = time + Math.Max(1, (int)Math.Round(Model.TravelSeconds(segment, time)));
        if (progress.Listens)
        {
            var station = driver.Driver.Radio;
            for (var at = radio.NextAiring(time, station); at <= exit; at = radio.NextAiring(at, station))
            {
                var bulletin = radio.Bulletin(at, station);
                if (radio.Hear(bulletin, knowledge))
                {
                    progress.Add(new DriveEvent(at, DriveEventKind.HeardBulletin, -1, "", bulletin.Text));
                }
            }
        }

        progress.Add(new DriveLeg(arc, segment, time, exit, Model.FreeFlowSeconds(segment), leg));
        progress.Time = exit;
        progress.Node = Graph.Target(arc);
    }

    private void GetStuck(DriveProgress progress)
    {
        progress.Status = DriveStatus.Stuck;
        progress.Add(new DriveEvent(
            progress.Time, DriveEventKind.Stuck, -1, "", TextTemplate.Fill(notes.Stuck, ("driver", progress.Who), ("place", progress.Place))));
    }

    // What the driver finds driving onto a segment: queues they didn't know of, and jams.
    private void See(DriveProgress progress, int segment, ref DelaySplit leg)
    {
        var knowledge = progress.Driver.Knowledge;
        var time = progress.Time;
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
            if (progress.Seen.Add(incident.Id))
            {
                progress.Add(new DriveEvent(time, DriveEventKind.SawQueue, segment, incident.Id, TextTemplate.Fill(
                    notes.Queue, ("driver", progress.Who), ("road", incident.Road), ("reason", Reason(incident.Kind)))));
            }
        }

        // A jam is rush hour: a queue an incident explains was reported as the incident above.
        var road = Map.Segment(segment).Name;
        if (Model.CongestionLevel(segment, time) >= jamLevel
            && !incidents.Any(i => i.IsActive(time) && i.Affects(segment))
            && knowledge.ReportJam(segment, Model.RushHourFactor(segment, time), time, time + radio.AdvisoryInterval)
            && progress.Seen.Add($"jam {road}"))
        {
            progress.Add(new DriveEvent(time, DriveEventKind.SawQueue, segment, "", TextTemplate.Fill(
                notes.Queue, ("driver", progress.Who), ("road", road), ("reason", notes.Reasons.Jam))));
        }
    }

    private bool Differs(int previousStep, RoutePlan plan)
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
    private string RerouteNote(string who, int previousStep, int now, TrafficKnowledge knowledge, RoutePlan plan)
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
