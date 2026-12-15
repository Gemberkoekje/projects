namespace GemberMarket.Core.Content;

/// <summary>The traffic radio's schedule (BUILD_BRIEF §6.4).</summary>
public sealed record RadioBalance
{
    /// <summary>The news radio's traffic news, every this many minutes from midnight: accidents that started or ended since the last.</summary>
    public required int NewsEveryMinutes { get; init; }

    /// <summary>The traffic advisory on every station, every this many minutes from midnight: everything on now, plus jams.</summary>
    public required int AdvisoryEveryMinutes { get; init; }

    /// <summary>The congestion level from rush hour alone at which the advisory reports a road as jammed.</summary>
    public required int AdvisoryJamLevel { get; init; }
}
