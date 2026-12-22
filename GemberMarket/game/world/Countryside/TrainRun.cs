using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>Where a train is on its line at any time. At the end of the line it starts again at the beginning.</summary>
/// <param name="Line">The railway.</param>
/// <param name="Rule">The train.</param>
internal sealed record TrainRun(HeightLine Line, TrainRule Rule)
{
    /// <summary>The length of a carriage with its coupling, in metres.</summary>
    public const float CarLength = 26.6f;

    /// <summary>The length of the train.</summary>
    public float Length => Rule.Cars * CarLength;

    /// <summary>Which side of the railway's middle it keeps to: right of the way it goes.</summary>
    public float Side => Rule.Backwards ? -RailwayBuilder.ToTrack : RailwayBuilder.ToTrack;

    /// <summary>How far its front has come along the line, counted the way it goes.</summary>
    /// <param name="time">The country's time, in seconds.</param>
    public float Front(double time)
    {
        var whole = Line.Length + Length;
        var start = Rule.Backwards ? Line.Length - Rule.At : Rule.At;
        var front = (start + (Rule.Speed * (time - Rule.Time))) % whole;
        return (float)(front < 0 ? front + whole : front);
    }

    /// <summary>
    /// How many seconds it is away from a point of the line: above 0 before its front is there, 0 while it passes, and
    /// below 0 once its rear has gone.
    /// </summary>
    /// <param name="at">The point, along the line.</param>
    /// <param name="time">The country's time.</param>
    public double Until(float at, double time)
    {
        var there = (Rule.Backwards ? Line.Length - at : at) - Front(time);
        return there > 0 ? there / Rule.Speed : Math.Min(0, (there + Length) / Rule.Speed);
    }
}
