namespace GemberMarket.Presentation.World.Rules;

/// <summary>One take of a film: a piece of a feed's time, seen by one camera without a cut.</summary>
internal sealed record TakeRule
{
    /// <summary>The take's id; screenshot mode names its pictures after it.</summary>
    public required string Id { get; init; }

    /// <summary>What its start is counted from.</summary>
    public required TakeMoment From { get; init; }

    /// <summary>How many seconds after that moment it starts; negative is before.</summary>
    public double After { get; init; }

    /// <summary>For a start at a point the vehicle passes: the segment.</summary>
    public string Segment { get; init; } = "";

    /// <summary>Where along that segment, 0 at its start node and 1 at its end.</summary>
    public double At { get; init; } = 0.5;

    /// <summary>For a camera that stands somewhere or looks at a place: the segment that place is beside.</summary>
    public string PlaceSegment { get; init; } = "";

    /// <summary>Where along the place's segment.</summary>
    public double PlaceAt { get; init; } = 0.5;

    /// <summary>How far to the right of that segment, in metres; negative is left.</summary>
    public double PlaceOffset { get; init; }

    /// <summary>How high a standing camera is, in metres.</summary>
    public double PlaceHeight { get; init; } = 2;

    /// <summary>How long the take is.</summary>
    public required double Seconds { get; init; }

    /// <summary>How the camera follows.</summary>
    public required TakeCamera Camera { get; init; }

    /// <summary>The camera's looks, spread evenly over the take: one to hold, more to move smoothly from one to the next.</summary>
    public required IReadOnlyList<CameraLook> Looks { get; init; }
}
