using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Staff;
using GemberMarket.Core.Text;

namespace GemberMarket.Core.Traffic;

/// <summary>
/// The news agency (BUILD_BRIEF §6.4, designer's answer to Q4). The news radio airs every 15 minutes and
/// reports incidents that started or ended since its last bulletin. The traffic advisory airs every hour on
/// both stations and reports every incident going on plus the roads with jams. News listeners hear both;
/// music listeners only the advisory, so an accident at 08:07 reaches a veteran at 08:15 and a rookie at 09:00.
/// </summary>
public sealed class TrafficRadio
{
    private readonly ITrafficModel model;
    private readonly RadioTextsFile texts;
    private readonly int jamLevel;

    /// <summary>The radio for a traffic model.</summary>
    /// <param name="model">The traffic it reports on.</param>
    /// <param name="content">The radio's intervals and texts.</param>
    public TrafficRadio(ITrafficModel model, TrafficContent content)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(content);
        this.model = model;
        texts = content.Radio;
        NewsInterval = content.Balance.Radio.NewsEveryMinutes * 60;
        AdvisoryInterval = content.Balance.Radio.AdvisoryEveryMinutes * 60;
        jamLevel = content.Balance.Radio.AdvisoryJamLevel;
    }

    /// <summary>Seconds between news bulletins.</summary>
    public int NewsInterval { get; }

    /// <summary>Seconds between traffic advisories.</summary>
    public int AdvisoryInterval { get; }

    /// <summary>The first time after <paramref name="after"/> that a station airs traffic.</summary>
    /// <param name="after">Game seconds.</param>
    /// <param name="station">The station.</param>
    /// <returns>Game seconds.</returns>
    public int NextAiring(int after, RadioStation station)
    {
        var interval = station == RadioStation.News ? NewsInterval : AdvisoryInterval;
        return ((after / interval) + 1) * interval;
    }

    /// <summary>When an incident is first on the radio: the next news after an accident, the announcement for the rest.</summary>
    /// <param name="incident">The incident.</param>
    /// <returns>Game seconds.</returns>
    public int FirstAired(Incident incident)
    {
        ArgumentNullException.ThrowIfNull(incident);
        return incident.Foreseeable ? incident.AnnouncedAt : (incident.Start + NewsInterval - 1) / NewsInterval * NewsInterval;
    }

    /// <summary>What a station airs at a time; the items are empty when it airs nothing then.</summary>
    /// <param name="time">Game seconds.</param>
    /// <param name="station">The station.</param>
    /// <returns>The bulletin.</returns>
    public RadioBulletin Bulletin(int time, RadioStation station)
    {
        var news = station == RadioStation.News && time % NewsInterval == 0;
        var advisory = time % AdvisoryInterval == 0;
        var items = new List<RadioItem>();
        var incidents = model.Incidents;
        for (var i = 0; i < incidents.Count; i++)
        {
            var incident = incidents[i];
            var startedNow = incident.Start > time - NewsInterval && incident.Start <= time;
            var endedNow = incident.End > time - NewsInterval && incident.End <= time;
            if (advisory && incident.IsActive(time))
            {
                items.Add(new RadioItem(RadioItemKind.Active, i, incident.Road, []));
            }
            else if (news && startedNow && incident.IsActive(time))
            {
                items.Add(new RadioItem(RadioItemKind.Started, i, incident.Road, []));
            }
            else if (news && endedNow && !startedNow)
            {
                items.Add(new RadioItem(RadioItemKind.Cleared, i, incident.Road, []));
            }
        }

        if (advisory)
        {
            AddJams(time, items);
        }

        return new RadioBulletin(time, station, advisory, items, Describe(time, items));
    }

    /// <summary>
    /// Applies what a bulletin says to someone's knowledge: incidents become known, cleared ones are dropped,
    /// and jams are assumed to last until the next advisory. An advisory lists everything going on, so an
    /// incident they knew of that it leaves out has cleared.
    /// </summary>
    /// <param name="bulletin">The bulletin heard.</param>
    /// <param name="knowledge">The listener's knowledge.</param>
    /// <returns>True when it told them something new.</returns>
    public bool Hear(RadioBulletin bulletin, TrafficKnowledge knowledge)
    {
        ArgumentNullException.ThrowIfNull(bulletin);
        ArgumentNullException.ThrowIfNull(knowledge);
        var news = false;
        foreach (var item in bulletin.Items)
        {
            switch (item.Kind)
            {
                case RadioItemKind.Started or RadioItemKind.Active when knowledge.Awareness(item.Incident) == IncidentAwareness.None:
                    news |= knowledge.Learn(item.Incident, IncidentAwareness.Active);
                    break;
                case RadioItemKind.Cleared:
                    news |= knowledge.Learn(item.Incident, IncidentAwareness.Cleared);
                    break;
                case RadioItemKind.Jam:
                    foreach (var segment in item.Segments)
                    {
                        news |= knowledge.ReportJam(
                            segment, model.RushHourFactor(segment, bulletin.Time), bulletin.Time, bulletin.Time + AdvisoryInterval);
                    }

                    break;
                default:
                    break;
            }
        }

        if (bulletin.IsAdvisory)
        {
            for (var i = 0; i < model.Incidents.Count; i++)
            {
                if (knowledge.Awareness(i) == IncidentAwareness.Active && !bulletin.Items.Any(item => item.Incident == i))
                {
                    news |= knowledge.Learn(i, IncidentAwareness.Cleared);
                }
            }
        }

        return news;
    }

    // Roads with segments at or above the jam level, leaving out queues an incident on the list explains.
    private void AddJams(int time, List<RadioItem> items)
    {
        var jams = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var order = new List<string>();
        var map = model.Map;
        for (var s = 0; s < map.SegmentCount; s++)
        {
            if (model.CongestionLevel(s, time) < jamLevel || model.Incidents.Any(i => i.IsActive(time) && i.Affects(s)))
            {
                continue;
            }

            var road = map.Segment(s).Name;
            if (!jams.TryGetValue(road, out var segments))
            {
                jams.Add(road, segments = []);
                order.Add(road);
            }

            segments.Add(s);
        }

        items.AddRange(order.Select(road => new RadioItem(RadioItemKind.Jam, -1, road, jams[road])));
    }

    private string Describe(int time, List<RadioItem> items)
    {
        var parts = items.Select(item => TextTemplate.Fill(
            item.Kind switch
            {
                RadioItemKind.Cleared => texts.Cleared,
                RadioItemKind.Jam => texts.Jam,
                _ => model.Incidents[item.Incident].Kind switch
                {
                    IncidentKind.Roadworks => texts.Roadworks,
                    IncidentKind.LocalEvent => texts.LocalEvent,
                    _ => texts.Accident,
                },
            },
            ("road", item.Road)));
        var said = items.Count == 0 ? texts.Quiet : string.Join(texts.Separator, parts);
        return TextTemplate.Fill(texts.Bulletin, ("time", GameTime.Clock(time)), ("items", said));
    }
}
