namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// A train. Times are in seconds from when the film's van sets off, and in a world without a film from when it is first
/// seen. At the end of the line it starts again at the beginning.
/// </summary>
internal sealed record TrainRule
{
    /// <summary>Which of the railways it runs on, by its place in the list.</summary>
    public required int Railway { get; init; }

    /// <summary>Where along the railway its front is at that time.</summary>
    public required double At { get; init; }

    /// <summary>The time.</summary>
    public required double Time { get; init; }

    /// <summary>Its speed, in m/s.</summary>
    public required double Speed { get; init; }

    /// <summary>How many carriages it has.</summary>
    public required int Cars { get; init; }

    /// <summary>Whether it runs from the line's end to its beginning.</summary>
    public bool Backwards { get; init; }
}
