namespace GemberMarket.Core.Traffic;

/// <summary>
/// What one driver (or the control room) knows about traffic (BUILD_BRIEF §6.4): whether they know the
/// rush hours, which incidents they've heard of or seen, and jams reported on the radio. Every change bumps
/// <see cref="Version"/>, which tells the driver to re-plan at the next junction.
/// </summary>
public sealed class TrafficKnowledge
{
    private readonly double[] jamFactor;
    private readonly int[] jamUntil;
    private IncidentAwareness[] awareness = [];

    /// <summary>Knowledge for a map, knowing nothing yet.</summary>
    /// <param name="segmentCount">The map's segment count.</param>
    /// <param name="knowsRushHour">Whether they know the rush-hour curves (rookies don't).</param>
    public TrafficKnowledge(int segmentCount, bool knowsRushHour)
    {
        jamFactor = new double[segmentCount];
        jamUntil = new int[segmentCount];
        KnowsRushHour = knowsRushHour;
    }

    /// <summary>Whether they plan with the rush-hour curves or with free-flow times.</summary>
    public bool KnowsRushHour { get; }

    /// <summary>Goes up with every change.</summary>
    public int Version { get; private set; }

    /// <summary>What they know of an incident.</summary>
    /// <param name="incident">The incident's index in the traffic model.</param>
    /// <returns>None until they hear of it or see it.</returns>
    public IncidentAwareness Awareness(int incident) =>
        incident < awareness.Length ? awareness[incident] : IncidentAwareness.None;

    /// <summary>Records what they now know of an incident.</summary>
    /// <param name="incident">The incident's index.</param>
    /// <param name="what">Active or cleared.</param>
    /// <returns>True when that is news to them.</returns>
    public bool Learn(int incident, IncidentAwareness what)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(incident);
        if (Awareness(incident) == what)
        {
            return false;
        }

        if (incident >= awareness.Length)
        {
            Array.Resize(ref awareness, Math.Max(incident + 1, awareness.Length * 2));
        }

        awareness[incident] = what;
        Version++;
        return true;
    }

    /// <summary>
    /// Whether they, planning now, expect an incident to be going on at a time. A foreseeable incident is
    /// expected in its hours once announced; an accident from when they hear of it or see it until they hear
    /// it has cleared, since nobody knows when an accident will be cleared.
    /// </summary>
    /// <param name="incident">The incident.</param>
    /// <param name="index">The incident's index in the traffic model.</param>
    /// <param name="time">The game time in question.</param>
    /// <param name="now">Game seconds now.</param>
    /// <returns>True when they expect it.</returns>
    public bool Expects(Incident incident, int index, int time, int now)
    {
        ArgumentNullException.ThrowIfNull(incident);
        var what = Awareness(index);
        if (what == IncidentAwareness.Cleared)
        {
            return false;
        }

        return incident.Foreseeable
            ? (what == IncidentAwareness.Active || now >= incident.AnnouncedAt) && incident.IsActive(time)
            : what == IncidentAwareness.Active && time >= incident.Start;
    }

    /// <summary>The rush-hour factor they assume for a segment from a reported jam, or 1.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="time">The game time they'd enter it.</param>
    /// <returns>The factor.</returns>
    public double JamFactor(int segment, int time) => time < jamUntil[segment] ? jamFactor[segment] : 1;

    /// <summary>Records a jam heard on the radio or seen on the road, assumed to last until a time.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="factor">The rush-hour factor there.</param>
    /// <param name="time">When they hear or see it.</param>
    /// <param name="until">When they stop assuming it.</param>
    /// <returns>True when it is worse than they thought, which is news to them; never for those who know the rush hours.</returns>
    public bool ReportJam(int segment, double factor, int time, int until)
    {
        // Someone who knows the rush hours expected this already, and keeping the factor would make them
        // assume the peak goes on after it has eased.
        if (KnowsRushHour)
        {
            return false;
        }

        var news = factor > JamFactor(segment, time) + 1e-9;
        jamFactor[segment] = factor;
        jamUntil[segment] = until;
        if (news)
        {
            Version++;
        }

        return news;
    }
}
