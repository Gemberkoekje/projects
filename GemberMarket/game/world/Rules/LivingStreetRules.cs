namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// The living street (W3), world/street.json: which scripted feed plays, how fast, which model each livery wears,
/// the follow camera, the delivery at a store, and the capture and frame-time runs.
/// </summary>
internal sealed record LivingStreetRules
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The feed (world/feeds/&lt;id&gt;.json) played when the command line names none.</summary>
    public required string Feed { get; init; }

    /// <summary>Game seconds per real second in the street view (Q20).</summary>
    public required double Pace { get; init; }

    /// <summary>Game seconds of traffic run before the feed starts, so the streets are already busy.</summary>
    public required double WarmUp { get; init; }

    /// <summary>The time of day, "HH:mm:ss", for screenshot views that don't give their own.</summary>
    public required string ShotTime { get; init; }

    /// <summary>The model (kit/models.json) for each livery in the feed.</summary>
    public required IReadOnlyDictionary<string, string> Liveries { get; init; }

    /// <summary>The follow camera.</summary>
    public required FollowRules Follow { get; init; }

    /// <summary>The van at a store: pulling in, lights, doors, the driver and the roll cages.</summary>
    public required DeliveryRules Delivery { get; init; }

    /// <summary>The short film for the designer (--capture).</summary>
    public required CaptureRules Capture { get; init; }

    /// <summary>The frame-time run (--perf).</summary>
    public required PerfRules Perf { get; init; }
}
