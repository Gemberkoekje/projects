using GemberMarket.Core.Game;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Content;

/// <summary>
/// An incident a scenario scripts (BUILD_BRIEF §7.3). An accident has one segment and spills back along its road;
/// roadworks and local events cover their segments and are announced on <see cref="AnnouncedDay"/>.
/// </summary>
public sealed record ScenarioIncident
{
    /// <summary>The incident's id.</summary>
    public required string Id { get; init; }

    /// <summary>Accident, roadworks or local event.</summary>
    public required IncidentKind Kind { get; init; }

    /// <summary>The scenario day it happens on, from 1.</summary>
    public required int Day { get; init; }

    /// <summary>When it starts.</summary>
    public required ClockTime Start { get; init; }

    /// <summary>When it ends, on the same day.</summary>
    public required ClockTime End { get; init; }

    /// <summary>The segments it covers; an accident names one.</summary>
    public required IReadOnlyList<string> Segments { get; init; }

    /// <summary>For roadworks and local events: the day, from 1, from whose plan time they are known.</summary>
    public int AnnouncedDay { get; init; }
}
